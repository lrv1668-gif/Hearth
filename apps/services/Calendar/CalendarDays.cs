using System.Globalization;
using Calendar.Records;

namespace Calendar;

/// <summary>
/// The household-local days an item occurs on, so a Fri–Sun trip is found on Saturday too and
/// the frontend never has to work out where an event ends.
/// </summary>
public static class CalendarDays
{
    /// <summary>
    /// The "YYYY-MM-DD" days of <paramref name="item"/> that fall between <paramref name="first"/> and
    /// <paramref name="last"/>, in order. That window is also the cap on a runaway span: an event
    /// running for years lists only the days being asked about. An all-day item's end is
    /// exclusive; a timed item that ends exactly at midnight doesn't reach the next day. Days are
    /// read in <paramref name="zone"/>, or in each time's own offset when the household has none.
    /// A task gives its due day; an undated or unreadable item gives none.
    /// </summary>
    public static List<string> For(CalendarItem item, TimeZoneInfo? zone, DateOnly first, DateOnly last)
    {
        if (!TryRange(item, zone, out var startDay, out var endDay)) return [];

        var days = new List<string>();
        var to   = endDay < last ? endDay : last;
        for (var day = startDay > first ? startDay : first; day <= to; day = day.AddDays(1))
            days.Add(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        return days;
    }

    private static bool TryRange(CalendarItem item, TimeZoneInfo? zone, out DateOnly startDay, out DateOnly endDay)
    {
        startDay = endDay = default;
        if (item.Start is null) return false;

        if (item.IsAllDay)
        {
            if (!TryDate(item.Start, out startDay)) return false;
            endDay = startDay;
            // The end is the day after the last one: a one-day event on the 19th ends "…-20"
            if (item.End is not null && TryDate(item.End, out var exclusiveEnd) && exclusiveEnd > startDay)
                endDay = exclusiveEnd.AddDays(-1);
            return true;
        }

        if (!TryInstant(item.Start, out var start)) return false;
        startDay = endDay = DateOnly.FromDateTime(Local(start, zone).DateTime);

        if (item.End is not null && TryInstant(item.End, out var end) && end > start)
        {
            var localEnd = Local(end, zone);
            endDay = DateOnly.FromDateTime(localEnd.DateTime);
            // Ending at midnight sharp finishes the day before
            if (localEnd.TimeOfDay == TimeSpan.Zero && endDay > startDay) endDay = endDay.AddDays(-1);
        }
        return true;
    }

    private static DateTimeOffset Local(DateTimeOffset at, TimeZoneInfo? zone) =>
        zone is null ? at : TimeZoneInfo.ConvertTime(at, zone);

    private static bool TryDate(string text, out DateOnly date) =>
        DateOnly.TryParseExact(text.Length >= 10 ? text[..10] : text, "yyyy-MM-dd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static bool TryInstant(string text, out DateTimeOffset at) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out at);
}
