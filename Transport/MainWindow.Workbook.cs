using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using System.IO;
using Microsoft.Win32;

namespace Transport.Desktop;

public sealed partial class MainWindow
{
    private const string ReadableBooks = "Excel|*.xlsx;*.xls;*.xlsm;*.xlsb";
    private const string WritableBooks = "Excel|*.xlsx;*.xls;*.xlsm";

    private void ExportOptions_Click(object? sender, RoutedEventArgs e) =>
        WorkbookExportOptions.Visibility = WorkbookExportOptions.IsVisible ?
            Visibility.Collapsed : Visibility.Visible;

    private async void Import_Click(object? sender, RoutedEventArgs e) => await RunWorkbookAction(async () =>
    {
        var file = PickWorkbook("Выберите книгу для импорта", ReadableBooks);
        if (file is null)
            return;
        if (Path.GetExtension(Path.GetFileName(file)).ToLowerInvariant() is not (".xlsx" or ".xls" or ".xlsm" or ".xlsb"))
            throw new FormatException("Выберите файл XLSX, XLS, XLSM или XLSB.");

        IReadOnlyList<string> sheets;
        await using (var stream = File.OpenRead(file))
            sheets = await Task.Run(() => TransportWorkbook.SheetNames(stream));

        var dialog = new WorkbookImportWindow(file, sheets);
        dialog.Owner = this;
        dialog.ShowDialog();
        var table = dialog.Result;
        if (table is null)
            return;

        ApplyInput(table);
        ShowWorkbookStatus($"Загружено из «{Path.GetFileName(file)}» · {table.Rows} × {table.Columns}");
    });

    private async void ExportNew_Click(object? sender, RoutedEventArgs e) => await RunWorkbookAction(async () =>
    {
        var table = ReadTable();
        var dialog = new SaveFileDialog {
            FileName = "Транспортная задача", DefaultExt = ".xlsx",
            Filter = "Excel (*.xlsx)|*.xlsx|Excel 97–2003 (*.xls)|*.xls|Excel (*.xlsm)|*.xlsm"
        };
        if (dialog.ShowDialog(this) == true)
        {
            string path = dialog.FileName;
            if (File.Exists(path))
            {
                string temp = Path.Combine(Path.GetDirectoryName(path)!, Guid.NewGuid()+Path.GetExtension(path));
                try {
                    string sheet = await Task.Run(() => TransportWorkbook.Export(temp, table, _northwest, _minimum));
                    File.Move(temp, path, true);
                    ShowWorkbookStatus($"Сохранён лист «{sheet}» в книге «{Path.GetFileName(path)}».");
                } finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            else await ExportWorkbook(path, table);
        }
    });

    private async void ExportExisting_Click(object? sender, RoutedEventArgs e) => await RunWorkbookAction(async () =>
    {
        var table = ReadTable();
        var file = PickWorkbook("Выберите книгу для добавления нового листа", WritableBooks);
        if (file is not null)
            await ExportWorkbook(file, table);
    });

    private string? PickWorkbook(string title, string filter)
    {
        var dialog = new OpenFileDialog { Filter = filter, Title = title };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private async Task ExportWorkbook(string file, TransportTable table)
    {
        string path = file;
        var northwest = _northwest;
        var minimum = _minimum;
        string sheet = await Task.Run(() => TransportWorkbook.Export(path, table, northwest, minimum));
        ShowWorkbookStatus($"Сохранён лист «{sheet}» в книге «{Path.GetFileName(file)}».");
    }

    private async Task RunWorkbookAction(Func<Task> action)
    {
        WorkbookActions.IsEnabled = false;
        WorkbookExportOptions.Visibility = Visibility.Collapsed;
        InputPanel.IsEnabled = false;
        WorkbookStatus.Visibility = Visibility.Collapsed;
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
        WorkbookStatus.Visibility = Visibility.Visible;
        WorkbookStatus.Text = text;
        WorkbookStatus.Foreground = error ? Brushes.Firebrick : Brushes.Teal;
    }
}
