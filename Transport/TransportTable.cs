namespace Transport;

internal enum DummyPoint { None, Supplier, Consumer }

internal sealed class TransportTable
{
    public const int MaxPoints = 50;

    public TransportTable(int suppliers, int consumers, DummyPoint dummy = DummyPoint.None)
    {
        if (suppliers is < 1 or > MaxPoints || consumers is < 1 or > MaxPoints)
            throw new ArgumentOutOfRangeException(nameof(suppliers),
                $"Число поставщиков и потребителей должно быть от 1 до {MaxPoints}.");

        Suppliers = suppliers;
        Consumers = consumers;
        Dummy = dummy;
        Tariffs = new decimal?[Rows, Columns];
        Supply = new decimal?[Rows];
        Demand = new decimal?[Columns];
    }

    public int Suppliers { get; }
    public int Consumers { get; }
    public DummyPoint Dummy { get; }
    public int Rows => Suppliers + (Dummy == DummyPoint.Supplier ? 1 : 0);
    public int Columns => Consumers + (Dummy == DummyPoint.Consumer ? 1 : 0);
    public decimal?[,] Tariffs { get; }
    public decimal?[] Supply { get; }
    public decimal?[] Demand { get; }

    public string SupplierLabel(int row) => row < Suppliers ? $"A{row + 1}" : "Фикт. поставщик";
    public string ConsumerLabel(int column) => column < Consumers ? $"B{column + 1}" : "Фикт. потребитель";

    public TransportTable Balance()
    {
        decimal supply = Supply.Take(Suppliers).Sum(value => value ??
            throw new FormatException("Заполните запасы перед балансировкой."));
        decimal demand = Demand.Take(Consumers).Sum(value => value ??
            throw new FormatException("Заполните потребности перед балансировкой."));
        var dummy = supply.CompareTo(demand) switch
        {
            < 0 => DummyPoint.Supplier,
            > 0 => DummyPoint.Consumer,
            _ => DummyPoint.None
        };

        var balanced = new TransportTable(Suppliers, Consumers, dummy);
        Array.Copy(Supply, balanced.Supply, Suppliers);
        Array.Copy(Demand, balanced.Demand, Consumers);
        for (int row = 0; row < Suppliers; row++)
            for (int column = 0; column < Consumers; column++)
                balanced.Tariffs[row, column] = Tariffs[row, column];

        if (dummy == DummyPoint.Supplier)
        {
            balanced.Supply[Suppliers] = demand - supply;
            for (int column = 0; column < Consumers; column++)
                balanced.Tariffs[Suppliers, column] = 0;
        }
        else if (dummy == DummyPoint.Consumer)
        {
            balanced.Demand[Consumers] = supply - demand;
            for (int row = 0; row < Suppliers; row++)
                balanced.Tariffs[row, Consumers] = 0;
        }
        return balanced;
    }
}
