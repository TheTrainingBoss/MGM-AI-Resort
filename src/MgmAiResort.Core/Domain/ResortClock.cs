namespace MgmAiResort.Core.Domain;

/// <summary>
/// The resort's notion of "now", in Las Vegas time. For a repeatable stage demo the clock is
/// pinned to a fixed time of day (default 3:00 PM) on the current date.
/// </summary>
public sealed class ResortClock
{
    private static readonly TimeZoneInfo LasVegas = ResolveTimeZone();
    private readonly TimeOnly? _demoTime;

    public ResortClock(TimeOnly? demoTime = null) => _demoTime = demoTime;

    public DateTime Now
    {
        get
        {
            var real = TimeZoneInfo.ConvertTime(DateTime.UtcNow, LasVegas);
            return _demoTime is { } t ? DateOnly.FromDateTime(real).ToDateTime(t) : real;
        }
    }

    public DateOnly Today => DateOnly.FromDateTime(Now);

    public TimeOnly TimeOfDay => TimeOnly.FromDateTime(Now);

    public string Describe() => Now.ToString("dddd, MMMM d, yyyy 'at' h:mm tt") + " (Las Vegas time)";

    private static TimeZoneInfo ResolveTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time"); }
    }
}
