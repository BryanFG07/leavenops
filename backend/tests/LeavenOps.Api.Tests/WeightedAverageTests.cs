using LeavenOps.Api.Modules.Inventory;
using static LeavenOps.Api.Modules.Inventory.WeightedAverage;

namespace LeavenOps.Api.Tests;

public class WeightedAverageTests
{
    [Fact]
    public void Entries_move_the_average_and_exits_keep_it()
    {
        var b = Apply(new Balance(0m, null), 50m, 16m);      // opening 50 kg at 16
        b = Apply(b, 25m, 19m);                             // purchase 25 kg at 19
        var afterPurchase = b;
        b = Apply(b, -30m, null);                           // waste 30 kg at average

        Assert.Equal(new Balance(75m, 17m), afterPurchase);
        Assert.Equal(new Balance(45m, 17m), b);
    }

    [Fact]
    public void Entering_with_zero_or_negative_stock_takes_the_entry_cost()
    {
        Assert.Equal(new Balance(10m, 20m), Apply(new Balance(0m, 16m), 10m, 20m));
        Assert.Equal(new Balance(8m, 20m), Apply(new Balance(-2m, 16m), 10m, 20m));
    }

    [Fact]
    public void Unknown_cost_stays_unknown_until_a_costed_entry()
    {
        var opening = Apply(new Balance(0m, null), 5m, null);
        var purchase = Apply(opening, 5m, 30m);

        Assert.Equal(new Balance(5m, null), opening);
        Assert.Equal(new Balance(10m, 30m), purchase);
    }

    [Fact]
    public void Reversing_an_entry_restores_the_previous_average()
    {
        var before = new Balance(50m, 16m);
        var withPurchase = Apply(before, 25m, 19m);

        Assert.Equal(before, Apply(withPurchase, -25m, 19m));
    }

    [Fact]
    public void Reversing_an_expensive_entry_after_consumption_never_values_stock_at_zero()
    {
        var b = Apply(new Balance(10m, 10m), 2m, 100m);   // 12 at 25
        b = Apply(b, -5m, null);                          // consume 5 at 25
        var afterCancel = Apply(b, -2m, 100m);            // remove the 2 at 100: (7 x 25 - 200) / 5 < 0

        Assert.Equal(new Balance(5m, 25m), afterCancel);
    }

    [Fact]
    public void Removing_value_below_zero_keeps_the_average()
    {
        Assert.Equal(new Balance(-5m, 16m), Apply(new Balance(20m, 16m), -25m, 19m));
    }
}
