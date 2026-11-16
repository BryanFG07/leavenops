using LeavenOps.Api.Shared.Time;
using Microsoft.Extensions.Configuration;

namespace LeavenOps.Api.Tests;

public class BusinessClockTests
{
    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public void A_sale_at_11_30_pm_in_Monterrey_counts_on_that_day()
    {
        // 23:30 in Monterrey (UTC-6) is 05:30 UTC of the next day.
        var clock = new BusinessClock(new FixedTime(new DateTimeOffset(2026, 11, 17, 5, 30, 0, TimeSpan.Zero)),
            new ConfigurationBuilder().Build());

        Assert.Equal(new DateOnly(2026, 11, 16), clock.Today);
    }
}
