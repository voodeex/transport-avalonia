namespace Transport;

public sealed record Shipment(int Row, int Column, decimal Quantity, decimal Tariff)
{
    public decimal Cost => Quantity * Tariff;
}

public sealed record TransportPlan(decimal[,] Quantities, IReadOnlyList<Shipment> Steps, decimal Cost)
{
    public int RequiredBasisSize => Quantities.GetLength(0) + Quantities.GetLength(1) - 1;
    public bool IsDegenerate => Steps.Count < RequiredBasisSize;
}

public static class TransportSolver
{
    public static TransportPlan NorthwestCorner(decimal[,] tariffs, decimal[] supply, decimal[] demand)
    {
        Validate(tariffs, supply, demand);
        // Row-major order visits the northwest corner of the active rows and columns first.
        return Allocate(tariffs, supply, demand, Routes(supply.Length, demand.Length));
    }

    public static TransportPlan MinimumCost(decimal[,] tariffs, decimal[] supply, decimal[] demand)
    {
        Validate(tariffs, supply, demand);
        // OrderBy is stable, so equal tariffs are tried from top to bottom and left to right.
        var routes = Routes(supply.Length, demand.Length)
            .OrderBy(route => tariffs[route.Row, route.Column]);
        return Allocate(tariffs, supply, demand, routes);
    }

    private static TransportPlan Allocate(decimal[,] tariffs, decimal[] supply, decimal[] demand,
        IEnumerable<(int Row, int Column)> routes)
    {
        var remainingSupply = (decimal[])supply.Clone();
        var remainingDemand = (decimal[])demand.Clone();
        var quantities = new decimal[supply.Length, demand.Length];
        var steps = new List<Shipment>();

        foreach (var (row, column) in routes)
        {
            decimal quantity = Math.Min(remainingSupply[row], remainingDemand[column]);
            if (quantity == 0)
                continue;

            quantities[row, column] = quantity;
            remainingSupply[row] -= quantity;
            remainingDemand[column] -= quantity;
            steps.Add(new Shipment(row, column, quantity, tariffs[row, column]));
        }

        return new TransportPlan(quantities, steps.AsReadOnly(), steps.Sum(step => step.Cost));
    }

    private static IEnumerable<(int Row, int Column)> Routes(int rows, int columns)
    {
        for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++)
                yield return (row, column);
    }

    private static void Validate(decimal[,] tariffs, decimal[] supply, decimal[] demand)
    {
        if (supply.Length == 0 || demand.Length == 0 ||
            tariffs.GetLength(0) != supply.Length || tariffs.GetLength(1) != demand.Length)
            throw new ArgumentException("Размеры матрицы тарифов, запасов и потребностей не совпадают.");

        if (tariffs.Cast<decimal>().Any(value => value < 0) ||
            supply.Any(value => value < 0) || demand.Any(value => value < 0))
            throw new ArgumentException("Тарифы, запасы и потребности должны быть неотрицательными.");

        if (supply.Sum() != demand.Sum())
            throw new ArgumentException("Сумма запасов должна совпадать с суммой потребностей.");
    }
}
