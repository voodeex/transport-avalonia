using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Transport.Desktop;

internal sealed partial class WorkbookImportWindow : Window
{
    private readonly IStorageFile _file;

    public WorkbookImportWindow(IStorageFile file, IReadOnlyList<string> sheets)
    {
        _file = file;
        InitializeComponent();
        SheetChoice.ItemsSource = sheets;
        SheetChoice.SelectedIndex = 0;
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e) => Close();

    private async void Load_Click(object? sender, RoutedEventArgs e)
    {
        int sheet = SheetChoice.SelectedIndex;
        var ranges = new[] { TariffRange.Text?.Trim(), SupplyRange.Text?.Trim(), DemandRange.Text?.Trim() };
        int selectedRanges = ranges.Count(range => !string.IsNullOrEmpty(range));
        if (selectedRanges is not (0 or 3))
        {
            ShowStatus("Укажите все три диапазона или оставьте их пустыми.", error: true);
            return;
        }

        ShowStatus("Читаем лист…");
        LoadButton.IsEnabled = false;
        try
        {
            var mapping = selectedRanges == 0 ? null : new WorkbookRanges(ranges[0]!, ranges[1]!, ranges[2]!);
            await using var source = await _file.OpenReadAsync();
            var table = await Task.Run(() => TransportWorkbook.Import(source, sheet, mapping));
            if (IsVisible)
                Close(table);
        }
        catch (Exception error)
        {
            ShowStatus(error.Message, error: true);
        }
        finally
        {
            LoadButton.IsEnabled = true;
        }
    }

    private void ShowStatus(string text, bool error = false)
    {
        LoadStatus.IsVisible = true;
        LoadStatus.Text = text;
        LoadStatus.Classes.Set("error", error);
    }
}
