using System.IO;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using ExcelDataReader;


namespace Transport;

internal sealed record WorkbookRanges(string Tariffs, string Supply, string Demand);

internal static class TransportWorkbook
{
    private const string ExportSheet = "Транспортная задача";

    static TransportWorkbook() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static IReadOnlyList<string> SheetNames(Stream source)
    {
        using var reader = ExcelReaderFactory.CreateReader(source, new ExcelReaderConfiguration { LeaveOpen = true });
        var names = new List<string>();
        do
        {
            names.Add(reader.Name);
        } while (reader.NextResult());
        return names;
    }

    public static TransportTable Import(Stream source, int sheet, WorkbookRanges? ranges)
    {
        using var reader = ExcelReaderFactory.CreateReader(source, new ExcelReaderConfiguration { LeaveOpen = true });
        for (int index = 0; index < sheet; index++)
            if (!reader.NextResult())
                throw new FormatException("Выбранный лист отсутствует в книге.");

        return ranges is null ? ReadLabeledTable(reader) : ReadRanges(reader, ranges);
    }

    private static TransportTable ReadLabeledTable(IExcelDataReader reader)
    {
        int stockColumn = -1;
        bool dummyConsumerInHeader = false;
        var rows = new List<(int Index, object?[] Cells)>();
        while (reader.Read())
        {
            int header = FindHeader(reader, reader.FieldCount, "Запасы", "Запас", "Запас, т", "Supply", "Stock");
            if (header > 0)
            {
                stockColumn = header;
                dummyConsumerInHeader = EqualsLabel(GetValue(reader, header - 1), "Фикт. потребитель");
                rows.Clear();
                continue;
            }
            if (stockColumn < 0)
                continue;

            int demandLabel = FindHeader(reader, stockColumn, "Потребности", "Спрос, т", "Потребнрости", "Потребность", "Demand");
            if (demandLabel >= 0)
            {
                var body = rows.SkipWhile(row => string.IsNullOrWhiteSpace(row.Cells[demandLabel]?.ToString())).ToArray();
                int columns = stockColumn - demandLabel - 1;
                if (body.Length > 0 && columns > 0)
                {
                    bool dummySupplier = EqualsLabel(body[^1].Cells[demandLabel], "Фикт. поставщик");
                    // The consumer labels are on the stock header or on the following row.
                    bool dummyConsumer = dummyConsumerInHeader ||
                        rows.Take(rows.Count - body.Length).Any(row => EqualsLabel(row.Cells[stockColumn - 1], "Фикт. потребитель"));
                    var dummy = dummySupplier ? DummyPoint.Supplier : DummyPoint.None;
                    if (dummyConsumer)
                    {
                        if (dummySupplier)
                            throw new FormatException("В таблице указаны и фиктивный поставщик, и фиктивный потребитель.");
                        dummy = DummyPoint.Consumer;
                    }

                    var table = new TransportTable(body.Length - (dummy == DummyPoint.Supplier ? 1 : 0),
                        columns - (dummy == DummyPoint.Consumer ? 1 : 0), dummy);
                    for (int row = 0; row < table.Rows; row++)
                    {
                        table.Supply[row] = ReadNumber(body[row].Cells[stockColumn], body[row].Index, stockColumn);
                        for (int column = 0; column < table.Columns; column++)
                        {
                            int cell = demandLabel + column + 1;
                            table.Tariffs[row, column] = ReadNumber(body[row].Cells[cell], body[row].Index, cell);
                        }
                    }
                    for (int column = 0; column < table.Columns; column++)
                    {
                        int cell = demandLabel + column + 1;
                        table.Demand[column] = ReadNumber(GetValue(reader, cell), reader.Depth, cell);
                    }
                    return table;
                }
                stockColumn = -1;
                continue;
            }

            if (rows.Count >= TransportTable.MaxPoints + 3)
            {
                stockColumn = -1;
                continue;
            }
            var values = new object?[stockColumn + 1];
            for (int column = 0; column < values.Length; column++)
                values[column] = GetValue(reader, column);
            rows.Add((reader.Depth, values));
        }

        throw new FormatException("Таблица с заголовками «Запасы» и «Потребности» не найдена. Укажите диапазоны вручную.");
    }

    private static TransportTable ReadRanges(IExcelDataReader reader, WorkbookRanges ranges)
    {
        var tariffs = CellRange.Parse(ranges.Tariffs);
        var supply = CellRange.Parse(ranges.Supply);
        var demand = CellRange.Parse(ranges.Demand);
        var table = new TransportTable(tariffs.Height, tariffs.Width);
        if (!supply.IsVector(table.Rows) || !demand.IsVector(table.Columns))
            throw new FormatException("Диапазоны запасов и потребностей должны содержать по одному числу на поставщика и потребителя.");

        int bottom = Math.Max(tariffs.Bottom, Math.Max(supply.Bottom, demand.Bottom));
        while (reader.Read() && reader.Depth <= bottom)
        {
            int row = reader.Depth;
            if (tariffs.ContainsRow(row))
            {
                for (int column = tariffs.Left; column <= tariffs.Right; column++)
                    table.Tariffs[row - tariffs.Top, column - tariffs.Left] = ReadNumber(GetValue(reader, column), row, column);
            }
            ReadVectorRow(reader, row, supply, table.Supply);
            ReadVectorRow(reader, row, demand, table.Demand);
        }

        if (table.Tariffs.Cast<decimal?>().All(value => value is null) &&
            table.Supply.All(value => value is null) && table.Demand.All(value => value is null))
            throw new FormatException("В указанных диапазонах нет числовых данных.");
        return table;
    }

    private static void ReadVectorRow(IExcelDataReader reader, int row, CellRange range, decimal?[] values)
    {
        if (!range.ContainsRow(row))
            return;
        for (int column = range.Left; column <= range.Right; column++)
            values[row - range.Top + column - range.Left] = ReadNumber(GetValue(reader, column), row, column);
    }

    private static int FindHeader(IExcelDataReader reader, int columns, params string[] labels)
    {
        for (int column = 0; column < columns; column++)
        {
            if (GetValue(reader, column) is string value && labels.Any(label => EqualsLabel(value, label)))
                return column;
        }
        return -1;
    }

    private static object? GetValue(IExcelDataReader reader, int column) =>
        column < reader.FieldCount ? reader.GetValue(column) : null;

    private static bool EqualsLabel(object? value, string label) =>
        value is string text && text.Trim().Equals(label, StringComparison.OrdinalIgnoreCase);

    private static decimal? ReadNumber(object? value, int row, int column)
    {
        if (value is null || value is string blank && string.IsNullOrWhiteSpace(blank))
            return null;

        string text = Convert.ToString(value, CultureInfo.InvariantCulture)!.Trim().Replace(',', '.');
        if (decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal number) && number >= 0)
            return number;

        throw new FormatException($"Ячейка {ColumnName(column)}{row + 1} должна содержать неотрицательное число.");
    }

    public static string Export(string path, TransportTable table, TransportPlan? northwest, TransportPlan? minimum)
    {
        string extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension is not (".xls" or ".xlsx" or ".xlsm"))
            throw new FormatException("Для экспорта выберите книгу XLSX, XLSM или XLS.");

        var original = new FileInfo(path);
        bool exists = original.Exists;
        long length = exists ? original.Length : 0;
        DateTime modified = original.LastWriteTimeUtc;
        string temporary = Path.Combine(original.DirectoryName!, $".transport-{Guid.NewGuid():N}{extension}");
        try
        {
            if (exists)
                File.Copy(path, temporary);
            var rows = ExportRows(table, northwest, minimum);
            string sheet = extension == ".xls"
                ? WriteLegacy(temporary, exists, rows)
                : WriteOpenXml(temporary, exists, extension, rows, table.Columns);
            original.Refresh();
            if (original.Exists != exists || exists && (original.Length != length || original.LastWriteTimeUtc != modified))
                throw new IOException("Книга была изменена во время экспорта. Повторите сохранение.");

            File.Move(temporary, path, overwrite: exists);
            return sheet;
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static string WriteOpenXml(string path, bool exists, string extension, IEnumerable<object?[]> rows, int columns)
    {
        using var book = exists
            ? SpreadsheetDocument.Open(path, true)
            : SpreadsheetDocument.Create(path, extension == ".xlsm"
                ? SpreadsheetDocumentType.MacroEnabledWorkbook : SpreadsheetDocumentType.Workbook);
        var workbook = book.WorkbookPart ?? book.AddWorkbookPart();
        workbook.Workbook ??= new Workbook(new Sheets());
        if (book.DocumentType != (extension == ".xlsm" ? SpreadsheetDocumentType.MacroEnabledWorkbook : SpreadsheetDocumentType.Workbook))
            throw new FormatException("Расширение выбранного файла не соответствует типу книги Excel.");
        if (workbook.Workbook.WorkbookProtection?.LockStructure?.Value == true)
            throw new FormatException("Структура книги защищена. Выберите другую книгу для экспорта.");

        var sheets = workbook.Workbook.Sheets ?? workbook.Workbook.AppendChild(new Sheets());
        string name = NextSheetName(sheets.Elements<Sheet>().Select(sheet => sheet.Name?.Value));
        uint id = sheets.Elements<Sheet>().Select(sheet => sheet.SheetId?.Value ?? 0U).DefaultIfEmpty().Max() + 1;
        var worksheet = workbook.AddNewPart<WorksheetPart>();
        var data = new SheetData();
        worksheet.Worksheet = new Worksheet(
            new Columns(
                new Column { Min = 1U, Max = 1U, Width = 34, CustomWidth = true },
                new Column { Min = 2U, Max = 2U, Width = 28, CustomWidth = true },
                new Column { Min = 3U, Max = (uint)Math.Max(columns + 2, 5), Width = 20, CustomWidth = true }),
            data);
        uint rowNumber = 1;
        foreach (var values in rows)
        {
            var row = new Row { RowIndex = rowNumber };
            for (int column = 0; column < values.Length; column++)
            {
                string reference = ColumnName(column) + rowNumber;
                if (values[column] is decimal number)
                {
                    row.Append(new Cell
                    {
                        CellReference = reference,
                        CellValue = new CellValue(number.ToString(CultureInfo.InvariantCulture))
                    });
                }
                else if (values[column] is string text)
                {
                    row.Append(new Cell
                    {
                        CellReference = reference,
                        DataType = CellValues.InlineString,
                        InlineString = new InlineString(new Text(text))
                    });
                }
            }
            data.Append(row);
            rowNumber++;
        }
        sheets.Append(new Sheet { Id = workbook.GetIdOfPart(worksheet), Name = name, SheetId = id });
        worksheet.Worksheet.Save();
        workbook.Workbook.Save();
        return name;
    }

    private static string WriteLegacy(string path, bool exists, IEnumerable<object?[]> rows)
    {
        // Старый двоичный формат записывает отдельный экземпляр Excel.
        var type = Type.GetTypeFromProgID("Excel.Application") ??
            throw new InvalidOperationException("Для записи XLS нужен Excel. Выберите XLSX.");
        dynamic excel = Activator.CreateInstance(type)!;
        dynamic? book = null;
        try
        {
            excel.DisplayAlerts = false;
            excel.AutomationSecurity = 3;
            excel.EnableEvents = false;
            book = exists ? excel.Workbooks.Open(path, 0, false) : excel.Workbooks.Add(-4167);
            if (book.ReadOnly) throw new IOException("Книга доступна только для чтения.");
            var names = new List<string>();
            foreach (dynamic item in book.Sheets) names.Add(item.Name);
            string name = NextSheetName(names);
            dynamic sheet = exists ? book.Worksheets.Add() : book.Worksheets[1];
            sheet.Name = name;
            var data = rows.ToList();
            int width = data.Max(row => row.Length);
            var cells = new object?[data.Count, width];
            for (int i = 0; i < data.Count; i++)
                for (int j = 0; j < data[i].Length; j++)
                    cells[i,j] = data[i][j] is decimal n ? (double)n : data[i][j];
            sheet.Range["A1"].Resize[data.Count, width].Value2 = cells;
            sheet.UsedRange.Columns.AutoFit();
            if (exists) book.Save();
            else book.SaveAs(path, 56);
            return name;
        }
        finally
        {
            try { book?.Close(false); }
            finally { excel.Quit(); }
        }
    }

    private static string NextSheetName(IEnumerable<string?> names)
    {
        var existing = new HashSet<string?>(names, StringComparer.OrdinalIgnoreCase);
        string name = ExportSheet;
        for (int index = 2; existing.Contains(name); index++)
            name = $"{ExportSheet} ({index})";
        return name;
    }

    private static IEnumerable<object?[]> ExportRows(TransportTable table, TransportPlan? northwest, TransportPlan? minimum)
    {
        yield return ["Тарифы", .. Enumerable.Range(0, table.Columns).Select(table.ConsumerLabel), "Запасы"];
        for (int row = 0; row < table.Rows; row++)
        {
            var values = new object?[table.Columns + 2];
            values[0] = table.SupplierLabel(row);
            values[^1] = table.Supply[row];
            for (int column = 0; column < table.Columns; column++)
                values[column + 1] = table.Tariffs[row, column];
            yield return values;
        }
        yield return ["Потребности", .. table.Demand.Cast<object?>()];

        if (northwest is not null)
            foreach (var row in PlanRows(table, northwest, "Метод северо-западного угла"))
                yield return row;
        if (minimum is not null)
            foreach (var row in PlanRows(table, minimum, "Метод минимальных элементов"))
                yield return row;
    }

    private static IEnumerable<object?[]> PlanRows(TransportTable table, TransportPlan plan, string title)
    {
        yield return [];
        yield return [title, "Стоимость", plan.Cost];
        yield return ["Перевозки, т", .. Enumerable.Range(0, table.Columns).Select(table.ConsumerLabel), "Отправлено"];
        for (int row = 0; row < table.Rows; row++)
        {
            var quantities = Enumerable.Range(0, table.Columns).Select(column => plan.Quantities[row, column]).ToArray();
            yield return [table.SupplierLabel(row), .. quantities.Cast<object?>(), quantities.Sum()];
        }
        yield return ["Получено", .. table.Demand.Cast<object?>(), table.Demand.Sum()];
    }

    private static string ColumnName(int index)
    {
        string name = "";
        for (int number = index + 1; number > 0; number = (number - 1) / 26)
            name = (char)('A' + (number - 1) % 26) + name;
        return name;
    }

    private readonly record struct CellRange(int Top, int Left, int Bottom, int Right)
    {
        public int Height => Bottom - Top + 1;
        public int Width => Right - Left + 1;
        public bool ContainsRow(int row) => row >= Top && row <= Bottom;
        public bool IsVector(int length) => (Height == 1 && Width == length) || (Width == 1 && Height == length);

        public static CellRange Parse(string text)
        {
            var bounds = text.Replace("$", "").Trim().ToUpperInvariant().Split(':');
            if (bounds.Length is < 1 or > 2)
                throw InvalidRange(text);
            var start = Address(bounds[0], text);
            var end = Address(bounds[^1], text);
            if (end.Row < start.Row || end.Column < start.Column)
                throw InvalidRange(text);
            return new CellRange(start.Row, start.Column, end.Row, end.Column);
        }

        private static (int Row, int Column) Address(string address, string range)
        {
            var match = Regex.Match(address.Trim(), @"^([A-Z]{1,3})([1-9][0-9]{0,6})$");
            if (!match.Success)
                throw InvalidRange(range);
            int column = 0;
            foreach (char letter in match.Groups[1].Value)
                column = column * 26 + letter - 'A' + 1;
            int row = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
            if (row > 1_048_576 || column > 16_384)
                throw InvalidRange(range);
            return (row - 1, column - 1);
        }

        private static FormatException InvalidRange(string range) =>
            new($"Недопустимый диапазон «{range}». Используйте адрес ячейки или диапазон вида B4:F6.");
    }
}
