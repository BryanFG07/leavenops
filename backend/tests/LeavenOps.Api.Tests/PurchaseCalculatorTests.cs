using LeavenOps.Api.Modules.Catalog;
using LeavenOps.Api.Modules.Purchasing;

namespace LeavenOps.Api.Tests;

public class PurchaseCalculatorTests
{
    [Fact]
    public void Two_sacks_of_25_kg()
    {
        var line = PurchaseCalculator.CalculateLine(2m, 25m, UnitConverter.FactorTo(Units.Kilogram, Units.Kilogram), 800m);

        Assert.Equal(50m, line.BaseQuantity);
        Assert.Equal(16m, line.UnitCost);
        Assert.Equal(400m, line.PackagePrice);
        Assert.Equal(800m, line.Amount);
    }

    [Fact]
    public void Grams_are_converted_to_kilograms()
    {
        var line = PurchaseCalculator.CalculateLine(5m, 450m, UnitConverter.FactorTo(Units.Gram, Units.Kilogram), 350m);

        Assert.Equal(2.25m, line.BaseQuantity);
        Assert.Equal(155.555556m, line.UnitCost);
        Assert.Equal(70m, line.PackagePrice);
    }

    [Fact]
    public void Bulk_weight_gives_cost_per_kilogram()
    {
        var line = PurchaseCalculator.CalculateLine(2.5m, 1m, 1m, 125m);

        Assert.Equal(2.5m, line.BaseQuantity);
        Assert.Equal(50m, line.UnitCost);
    }

    [Fact]
    public void Amounts_round_to_cents_and_costs_to_six_decimals()
    {
        var line = PurchaseCalculator.CalculateLine(3m, 1m, 1m, 100.005m);

        Assert.Equal(100.01m, line.Amount);
        Assert.Equal(33.336667m, line.UnitCost);
        Assert.Equal(200.03m, PurchaseCalculator.Total([100.01m, 100.015m]));
    }

    [Fact]
    public void Kilograms_and_liters_never_convert()
    {
        Assert.False(UnitConverter.AreCompatible(Units.Kilogram, Units.Liter));
        Assert.Throws<InvalidOperationException>(() => UnitConverter.FactorTo(Units.Kilogram, Units.Liter));
    }

    [Theory]
    [InlineData(0, 25)]
    [InlineData(2, 0)]
    public void Zero_quantities_are_rejected(decimal count, decimal size) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PurchaseCalculator.CalculateLine(count, size, 1m, 10m));

    [Theory]
    [InlineData(16, 20.8, 0.3)]
    [InlineData(16, 11.2, -0.3)]
    public void Cost_change_is_relative_to_the_previous_cost(decimal previous, decimal current, decimal expected) =>
        Assert.Equal(expected, PurchaseCalculator.CostChange(previous, current));

    [Fact]
    public void No_previous_cost_means_no_change() => Assert.Null(PurchaseCalculator.CostChange(null, 10m));
}
