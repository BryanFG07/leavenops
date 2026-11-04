namespace LeavenOps.Api.Shared.Time;

// The business operates in a single local time zone (Business:TimeZone).
// Operation dates (purchase date, sale date) are local dates, not UTC.
public class BusinessClock(TimeProvider time, IConfiguration config)
{
    private readonly TimeZoneInfo _zone =
        TimeZoneInfo.FindSystemTimeZoneById(config["Business:TimeZone"] ?? "America/Monterrey");

    public DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), _zone).DateTime);
}
