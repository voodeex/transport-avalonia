using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Transport.Desktop;

public sealed partial class MainWindow
{
    private static readonly FilePickerFileType ReadableBooks = new("Книги Excel")
    {
        Patterns = ["*.xlsx", "*.xlsm", "*.xlsb", "*.xls"]
    };
    private static readonly FilePickerFileType WritableBooks = new("Книги Excel")
    {
        Patterns = ["*.xlsx", "*.xlsm", "*.xls"]
    };
    private static readonly FilePickerFileType[] NewBookFormats =
    [
        new("Книга Excel (.xlsx)") { Patterns = ["*.xlsx"] },
        new("Книга Excel с макросами (.xlsm)") { Patterns = ["*.xlsm"] },
        new("Книга Excel 97–2003 (.xls)") { Patterns = ["*.xls"] }
    ];

    private void ExportOptions_Click(object? sender, RoutedEventArgs e) =>
        WorkbookExportOptions.IsVisible = !WorkbookExportOptions.IsVisible;

    private async void Import_Click(object? sender, RoutedEventArgs e) => await RunWorkbookAction(async () =>
    {
        using var file = await PickWorkbook("Выберите книгу для импорта", ReadableBooks);
        if (file is null)
            return;
        if (Path.GetExtension(file.Name).ToLowerInvariant() is not (".xlsx" or ".xls" or ".xlsm" or ".xlsb"))
            throw new FormatException("Выберите файл XLSX, XLS, XLSM или XLSB.");

        IReadOnlyList<string> sheets;
        await using (var stream = await file.OpenReadAsync())
            sheets = await Task.Run(() => TransportWorkbook.SheetNames(stream));

        var dialog = new WorkbookImportWindow(file, sheets);
        var table = await dialog.ShowDialog<TransportTable?>(this);
        if (table is null)
            return;

        ApplyInput(table);
        ShowWorkbookStatus($"Загружено из «{file.Name}» · {table.Rows} × {table.Columns}");
    });

    private async void ExportNew_Click(object? sender, RoutedEventArgs e) => await RunWorkbookAction(async () =>
    {
        var table = ReadTable();
        using var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Сохранить книгу Excel",
            SuggestedFileName = "Транспортная задача",
            DefaultExtension = "xlsx",
            FileTypeChoices = NewBookFormats
        });
        if (file is not null)
            await ExportWorkbook(file, table);
    });

    private async void ExportExisting_Click(object? sender, RoutedEventArgs e) => await RunWorkbookAction(async () =>
    {
        var table = ReadTable();
        using var file = await PickWorkbook("Выберите книгу для добавления нового листа", WritableBooks);
        if (file is not null)
            await ExportWorkbook(file, table);
    });

    private async Task<IStorageFile?> PickWorkbook(string title, FilePickerFileType format)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            FileTypeFilter = [format]
        });
        return files.FirstOrDefault();
    }

    private async Task ExportWorkbook(IStorageFile file, TransportTable table)
    {
        string path = file.TryGetLocalPath() ??
            throw new IOException("Для сохранения выберите книгу в локальной папке.");
        var northwest = _northwest;
        var minimum = _minimum;
        string sheet = await Task.Run(() => TransportWorkbook.Export(path, table, northwest, minimum));
        ShowWorkbookStatus($"Сохранён лист «{sheet}» в книге «{file.Name}».");
    }

    private async Task RunWorkbookAction(Func<Task> action)
    {
        WorkbookActions.IsEnabled = false;
        WorkbookExportOptions.IsVisible = false;
        InputPanel.IsEnabled = false;
        WorkbookStatus.IsVisible = false;
        try
        {
            await action();
        }
        catch (Exception error)
        {
            ShowWorkbookStatus($"Не удалось выполнить операцию Excel. {error.Message}", error: true);
        }
        finally
        {
            InputPanel.IsEnabled = true;
            WorkbookActions.IsEnabled = true;
        }
    }

    private void ShowWorkbookStatus(string text, bool error = false)
    {
        WorkbookStatus.IsVisible = true;
        WorkbookStatus.Text = text;
        WorkbookStatus.Classes.Set("error", error);
    }
}
