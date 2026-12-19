using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using System.IO;
using Microsoft.Win32;

namespace Transport.Desktop;

public sealed partial class MainWindow : Window
{
    private const string NorthwestMethod = "Северо-западный угол";
    private const string MinimumMethod = "Минимальные элементы";

    private static readonly CultureInfo DisplayCulture = CultureInfo.GetCultureInfo("ru-RU");
    private static readonly decimal[,] ExampleTariffs =
    {
        { 22, 14, 16, 28, 30 },
        { 19, 17, 26, 36, 36 },
        { 37, 30, 31, 39, 41 }
    };
    private static readonly decimal[] ExampleSupply = [350, 200, 300];
    private static readonly decimal[] ExampleDemand = [170, 140, 200, 195, 145];

    private TransportTable _layout = null!;
    private TextBox[,] _tariffs = null!;
    private TextBox[] _supply = null!;
    private TextBox[] _demand = null!;
    private TransportPlan? _northwest;
    private TransportPlan? _minimum;

    public MainWindow()
    {
        InitializeComponent();
        LoadExample();
    }

    private void ApplyInput(TransportTable table, bool keepRealInputs = false)
    {
        var previous = _layout;
        var oldTariffs = _tariffs;
        var oldSupply = _supply;
        var oldDemand = _demand;

        _layout = table;
        _tariffs = new TextBox[table.Rows, table.Columns];
        _supply = new TextBox[table.Rows];
        _demand = new TextBox[table.Columns];
        InputGrid.Children.Clear();
        InputGrid.RowDefinitions.Clear();
        SetColumns(InputGrid, table);
        for (int row = 0; row < table.Rows + 2; row++)
            InputGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        SupplierCount.Text = table.Suppliers.ToString();
        ConsumerCount.Text = table.Consumers.ToString();
        AddLabel(InputGrid, 0, 0, "Тарифы", true);
        for (int column = 0; column < table.Columns; column++)
            AddLabel(InputGrid, 0, column + 1, table.ConsumerLabel(column), true, column >= table.Consumers);
        AddLabel(InputGrid, 0, table.Columns + 1, "Запасы", true);

        for (int row = 0; row < table.Rows; row++)
        {
            string supplier = table.SupplierLabel(row);
            bool dummy = row >= table.Suppliers;
            bool keepRow = keepRealInputs && !dummy && row < previous.Suppliers;
            AddLabel(InputGrid, row + 1, 0, supplier, true, dummy);
            for (int column = 0; column < table.Columns; column++)
            {
                bool dummyRoute = dummy || column >= table.Consumers;
                string? value = keepRow && column < previous.Consumers && !dummyRoute
                    ? oldTariffs[row, column].Text : InputText(table.Tariffs[row, column]);
                _tariffs[row, column] = AddInput(row + 1, column + 1,
                    $"Тариф {supplier} → {table.ConsumerLabel(column)}", value, dummy: dummyRoute);
            }
            _supply[row] = AddInput(row + 1, table.Columns + 1, $"Запас {supplier}",
                keepRow ? oldSupply[row].Text : InputText(table.Supply[row]), total: true, dummy: dummy);
        }

        AddLabel(InputGrid, table.Rows + 1, 0, "Потребности", true);
        for (int column = 0; column < table.Columns; column++)
        {
            bool dummy = column >= table.Consumers;
            string? value = keepRealInputs && !dummy && column < previous.Consumers
                ? oldDemand[column].Text : InputText(table.Demand[column]);
            _demand[column] = AddInput(table.Rows + 1, column + 1, $"Потребность {table.ConsumerLabel(column)}",
                value, total: true, dummy: dummy);
        }
        UpdateResults(calculate: false);
    }

    private TextBox AddInput(int row, int column, string label, string? value, bool total = false, bool dummy = false)
    {
        var input = new TextBox { Text = value, IsReadOnly = dummy };
        input.Background = dummy ? Brushes.Gainsboro : total ? Brushes.AliceBlue : Brushes.White;
        AutomationProperties.SetName(input, label);
        input.TextChanged += (_, _) => UpdateResults(false);
        AddCell(InputGrid, row, column, input);
        return input;
    }

    private void Reset_Click(object? sender, RoutedEventArgs e) => LoadExample();

    private void Clear_Click(object? sender, RoutedEventArgs e) =>
        ApplyInput(new TransportTable(_layout.Suppliers, _layout.Consumers));

    private void Resize_Click(object? sender, RoutedEventArgs e)
    {
        if (!int.TryParse(SupplierCount.Text, out int suppliers) ||
            !int.TryParse(ConsumerCount.Text, out int consumers) ||
            suppliers is < 1 or > TransportTable.MaxPoints || consumers is < 1 or > TransportTable.MaxPoints)
        {
            ShowStatus($"Укажите целое число от 1 до {TransportTable.MaxPoints} для каждой стороны.", error: true);
            return;
        }

        if (suppliers != _layout.Suppliers || consumers != _layout.Consumers)
            ApplyInput(new TransportTable((int)suppliers, (int)consumers), keepRealInputs: true);
    }

    private void Calculate_Click(object? sender, RoutedEventArgs e) => UpdateResults(calculate: true);

    private void Balance_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            var current = ReadTable();
            var balanced = current.Balance();
            if (current.Dummy == balanced.Dummy &&
                current.Supply.SequenceEqual(balanced.Supply) &&
                current.Demand.SequenceEqual(balanced.Demand) &&
                current.Tariffs.Cast<decimal?>().SequenceEqual(balanced.Tariffs.Cast<decimal?>()))
            {
                ShowStatus("Баланс уже соблюдён.");
                return;
            }

            ApplyInput(balanced);
            if (balanced.Dummy == DummyPoint.Supplier)
                ShowStatus($"Фиктивный поставщик добавлен · {Format(balanced.Supply[^1]!.Value)} т");
            else if (balanced.Dummy == DummyPoint.Consumer)
                ShowStatus($"Фиктивный потребитель добавлен · {Format(balanced.Demand[^1]!.Value)} т");
        }
        catch (FormatException error)
        {
            ShowStatus(error.Message, error: true);
        }
        catch (OverflowException)
        {
            ShowOverflow();
        }
    }

    private void LoadExample()
    {
        var table = new TransportTable(ExampleSupply.Length, ExampleDemand.Length);
        for (int row = 0; row < table.Rows; row++)
        {
            table.Supply[row] = ExampleSupply[row];
            for (int column = 0; column < table.Columns; column++)
                table.Tariffs[row, column] = ExampleTariffs[row, column];
        }
        for (int column = 0; column < table.Columns; column++)
            table.Demand[column] = ExampleDemand[column];
        ApplyInput(table);
        UpdateResults(calculate: true);
    }

    private TransportTable ReadTable()
    {
        var table = new TransportTable(_layout.Suppliers, _layout.Consumers, _layout.Dummy);
        for (int row = 0; row < table.Rows; row++)
        {
            table.Supply[row] = ReadNumber(_supply[row]);
            for (int column = 0; column < table.Columns; column++)
                table.Tariffs[row, column] = ReadNumber(_tariffs[row, column]);
        }
        for (int column = 0; column < table.Columns; column++)
            table.Demand[column] = ReadNumber(_demand[column]);
        return table;
    }

    private void UpdateResults(bool calculate)
    {
        ResultsPanel.Visibility = Visibility.Collapsed;
        NorthwestTab.Content = null;
        MinimumTab.Content = null;
        _northwest = null;
        _minimum = null;
        try
        {
            var table = ReadTable();
            if (table.Supply.Any(value => value is null) || table.Demand.Any(value => value is null))
            {
                ShowStatus("Заполните запасы и потребности.", error: calculate);
                return;
            }

            decimal totalSupply = table.Supply.Sum()!.Value;
            decimal totalDemand = table.Demand.Sum()!.Value;
            if (totalSupply != totalDemand)
            {
                ShowStatus($"Нарушен баланс. Запасы {Format(totalSupply)} т, потребности {Format(totalDemand)} т.",
                    error: true);
                return;
            }

            ShowStatus($"Баланс соблюдён · {Format(totalSupply)} т");
            if (!calculate)
                return;

            var tariffs = new decimal[table.Rows, table.Columns];
            for (int row = 0; row < table.Rows; row++)
                for (int column = 0; column < table.Columns; column++)
                    tariffs[row, column] = table.Tariffs[row, column] ??
                        throw new FormatException($"Введите тариф {table.SupplierLabel(row)} → {table.ConsumerLabel(column)}.");

            var supply = table.Supply.Select(value => value!.Value).ToArray();
            var demand = table.Demand.Select(value => value!.Value).ToArray();
            var northwest = TransportSolver.NorthwestCorner(tariffs, supply, demand);
            var minimum = TransportSolver.MinimumCost(tariffs, supply, demand);
            NorthwestTab.Header = $"{NorthwestMethod} · {Format(northwest.Cost)} ед.";
            NorthwestTab.Content = CreatePlanView(table, northwest);
            MinimumTab.Header = $"{MinimumMethod} · {Format(minimum.Cost)} ед.";
            MinimumTab.Content = CreatePlanView(table, minimum);

            bool minimumIsBetter = minimum.Cost < northwest.Cost;
            PlanTabs.SelectedItem = minimumIsBetter ? MinimumTab : NorthwestTab;
            string betterMethod = minimumIsBetter ? "минимальных элементов" : "северо-западного угла";
            ComparisonText.Text = northwest.Cost == minimum.Cost
                ? "Стоимость обоих планов одинакова."
                : $"План по методу {betterMethod} дешевле на {Format(Math.Abs(northwest.Cost - minimum.Cost))} ед.";
            _northwest = northwest;
            _minimum = minimum;
            ResultsPanel.Visibility = Visibility.Visible;
        }
        catch (FormatException error)
        {
            ShowStatus(error.Message, error: true);
        }
        catch (OverflowException)
        {
            ShowOverflow();
        }
    }

    private void ShowStatus(string text, bool error = false)
    {
        BalanceStatus.Text = text;
        BalanceStatus.Foreground = error ? Brushes.Firebrick : Brushes.Teal;
    }

    private void ShowOverflow() =>
        ShowStatus("Слишком большие значения для расчёта. Уменьшите исходные числа.", error: true);

    private static decimal? ReadNumber(TextBox input)
    {
        string text = (input.Text ?? "").Trim().Replace(',', '.');
        if (text.Length == 0)
            return null;
        if (decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal value))
            return value;

        throw new FormatException($"Поле «{AutomationProperties.GetName(input)}» требует неотрицательное число.");
    }

    private static StackPanel CreatePlanView(TransportTable table, TransportPlan plan)
    {
        var view = new StackPanel { Margin = new Thickness(0, 10, 0, 2) };
        view.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = CreatePlanGrid(table, plan.Quantities)
        });
        string kind = plan.IsDegenerate ? "вырожденный план" : "невырожденный план";
        view.Children.Add(new TextBlock
        {
            Text = $"Положительных перевозок {plan.Steps.Count} из {plan.RequiredBasisSize} · {kind}",
            Foreground = Brushes.SlateGray, Margin = new Thickness(4)
        });

        var steps = plan.Steps.Select((step, index) =>
            $"{index+1}. {table.SupplierLabel(step.Row)} → {table.ConsumerLabel(step.Column)}   " +
            $"{Format(step.Quantity)} × {Format(step.Tariff)} = {Format(step.Cost)}");
        view.Children.Add(new Expander {
            Header = "Порядок распределения груза",
            Content = new TextBlock { Text = string.Join(Environment.NewLine, steps), Margin = new Thickness(12) }
        });
        return view;
    }

    private static Grid CreatePlanGrid(TransportTable table, decimal[,] quantities)
    {
        var grid = new Grid();
        SetColumns(grid, table);
        AddTableRow(grid, 0, ["Перевозки, т", .. Enumerable.Range(0, table.Columns).Select(table.ConsumerLabel), "Отправлено"], true);

        var received = new decimal[table.Columns];
        for (int row = 0; row < table.Rows; row++)
        {
            decimal sent = 0;
            var cells = new List<string> { table.SupplierLabel(row) };
            for (int column = 0; column < table.Columns; column++)
            {
                decimal quantity = quantities[row, column];
                sent += quantity;
                received[column] += quantity;
                cells.Add(Format(quantity));
            }
            cells.Add(Format(sent));
            AddTableRow(grid, row + 1, cells);
        }
        AddTableRow(grid, table.Rows + 1, ["Получено", .. received.Select(Format), Format(received.Sum())], true);
        return grid;
    }

    private static void SetColumns(Grid grid, TransportTable table)
    {
        var definitions = grid.ColumnDefinitions;
        definitions.Clear();
        definitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        for (int column = 0; column < table.Columns; column++)
        {
            definitions.Add(new ColumnDefinition
            {
                MinWidth = column >= table.Consumers ? 125 : 68
            });
        }
        definitions.Add(new ColumnDefinition { Width = new GridLength(116) });

    }

    private static void AddTableRow(Grid grid, int row, IReadOnlyList<string> cells, bool heading = false)
    {
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int column = 0; column < cells.Count; column++)
            AddLabel(grid, row, column, cells[column], heading);
    }

    private static void AddLabel(Grid grid, int row, int column, string text, bool heading, bool dummy = false)
    {
        var label = new TextBlock
        {
            Text = text,
            TextAlignment = column == 0 ? TextAlignment.Left : TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FontWeight = heading ? FontWeights.SemiBold : FontWeights.Normal,
            TextWrapping = TextWrapping.Wrap
        };
        var cell = new Border {
            Child = label, Padding = new Thickness(7,4,7,4), Margin = new Thickness(1),
            Background = dummy ? Brushes.Gainsboro : heading ? Brushes.AliceBlue : Brushes.WhiteSmoke
        };
        AddCell(grid, row, column, cell);
    }

    private static void AddCell(Grid grid, int row, int column, UIElement control)
    {
        Grid.SetRow(control, row);
        Grid.SetColumn(control, column);
        grid.Children.Add(control);
    }

    private static string? InputText(decimal? value) =>
        value?.ToString("0.############################", DisplayCulture);

    private static string Format(decimal value) =>
        value.ToString("#,0.############################", DisplayCulture);
}
