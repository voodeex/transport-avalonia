using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using System.IO;
using Microsoft.Win32;

namespace Transport.Desktop;

public sealed partial class WorkbookImportWindow : Window
{
    internal TransportTable? Result { get; private set; }
    private readonly string _file;

    public WorkbookImportWindow(string file, IReadOnlyList<string> sheets)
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
            await using var source = File.OpenRead(_file);
            var table = await Task.Run(() => TransportWorkbook.Import(source, sheet, mapping));
            if (IsVisible)
                { Result = table; DialogResult = true; }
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
        LoadStatus.Visibility = Visibility.Visible;
        LoadStatus.Text = text;
        LoadStatus.Foreground = error ? Brushes.Firebrick : Brushes.Teal;
    }
}
