namespace Okf_Todo.Tests;

internal sealed class FixedTimeProvider(DateTimeOffset utcNow, TimeZoneInfo localTimeZone) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
    public override TimeZoneInfo LocalTimeZone => localTimeZone;

    // Both cases deliberately put the local calendar date on the other side of midnight from UTC.
    public static FixedTimeProvider AcrossMidnight(int offsetHours)
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(offsetHours), "Test", "Test");
        var utc = new DateTimeOffset(2026, 1, 1, offsetHours < 0 ? 0 : 23, 30, 0, TimeSpan.Zero);
        return new FixedTimeProvider(utc, zone);
    }
}
