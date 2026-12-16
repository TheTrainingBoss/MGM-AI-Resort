using System.Globalization;
using MgmAiResort.Core.Domain;

namespace MgmAiResort.Core.Tools;

internal static class ToolHelpers
{
    public const string NotSignedIn =
        "The guest is not signed in, so no guest-specific records can be accessed. Ask them to sign in with their room key or Lion Rewards number.";

    private static readonly string[] TimeFormats = ["h:mm tt", "h:mmtt", "h tt", "htt", "HH:mm", "H:mm", "HH", "H"];

    /// <summary>Accepts "today", "tonight", "tomorrow", weekday names or ISO dates.</summary>
    public static DateOnly ParseDate(string? value, ResortClock clock)
    {
        if (string.IsNullOrWhiteSpace(value)) return clock.Today;
        var v = value.Trim().ToLowerInvariant();
        if (v is "today" or "tonight" or "this evening" or "now") return clock.Today;
        if (v is "tomorrow" or "tomorrow night") return clock.Today.AddDays(1);
        if (Enum.TryParse<DayOfWeek>(v, true, out var dow))
        {
            var offset = ((int)dow - (int)clock.Today.DayOfWeek + 7) % 7;
            return clock.Today.AddDays(offset);
        }

        return DateOnly.TryParse(value, CultureInfo.InvariantCulture, out var d) ? d : clock.Today;
    }

    public static TimeOnly? ParseTime(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var v = value.Trim().ToUpperInvariant().Replace(".", "");
        if (v is "NOON") return new TimeOnly(12, 0);
        if (v is "MIDNIGHT") return new TimeOnly(23, 59);
        return TimeOnly.TryParseExact(v, TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t
            : TimeOnly.TryParse(v, CultureInfo.InvariantCulture, out t) ? t : null;
    }

    public static string Fmt(TimeOnly t) => t.ToString("h:mm tt", CultureInfo.InvariantCulture);

    public static string Fmt(DateOnly d) => d.ToString("dddd MMM d", CultureInfo.InvariantCulture);

    public static string Money(decimal amount) => amount.ToString("C0", CultureInfo.GetCultureInfo("en-US"));
}
