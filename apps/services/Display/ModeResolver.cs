using Display.Records;

namespace Display;

/// <summary>
/// Picks the frame's mode: a live override, else the first schedule rule whose window
/// holds the household's current time, else the schedule's default. A rotating rule
/// steps through its modes every <see cref="ModeRule.RotateMinutes"/> from its window's
/// start — worked out from the clock, so a restart doesn't lose its place — and holds
/// its step through <paramref name="quiet"/>'s quiet hours, moving on once they end.
/// </summary>
public static class ModeResolver
{
    public static ResolvedMode Resolve(
        ModeSchedule schedule, ModeOverride? manual, DateTimeOffset now, TimeZoneInfo zone, FrameSettings? quiet = null)
    {
        if (manual is not null && (manual.Until is null || manual.Until > now))
            return new ResolvedMode(manual.Mode, "override", manual.Until, manual.PhotoId);

        var local = TimeZoneInfo.ConvertTime(now, zone).DateTime;
        var until = NextBoundary(schedule, now, zone);
        if (schedule.Rules.FirstOrDefault(rule => Holds(rule, local)) is not { } match)
            return new ResolvedMode(schedule.DefaultMode, "default", until);
        if (!match.Rotates) return new ResolvedMode(match.Mode, "schedule", until);

        var (mode, step) = Rotation(match, local, now, zone, quiet);
        return new ResolvedMode(mode, "schedule", until is null || step < until ? step : until);
    }

    /// <summary>
    /// A rotating rule's mode at <paramref name="now"/> and when it next steps. Inside the
    /// quiet hours it keeps the step it was on when they began (or the window's first, if
    /// the window began during them) until they end.
    /// </summary>
    internal static (string Mode, DateTimeOffset NextStep) Rotation(
        ModeRule rule, DateTime local, DateTimeOffset now, TimeZoneInfo zone, FrameSettings? quiet)
    {
        var start = ToInstant(WindowStart(rule, local), zone);
        var interval = TimeSpan.FromMinutes(rule.RotateMinutes!.Value);
        var held = QuietHours.Holding(quiet, now, zone);
        var at = held is { } q ? (q.Start > start ? q.Start : start) : now;
        // Never before the window's start, even where a DST change bends the wall clock
        var step = Math.Max(0, (long)((at - start) / interval));
        var mode = rule.Modes[(int)(step % rule.Modes.Count)];
        return (mode, held?.End ?? start + interval * (step + 1));
    }

    /// <summary>When the window of <paramref name="rule"/> holding <paramref name="local"/> began; all-day rules begin at midnight.</summary>
    internal static DateTime WindowStart(ModeRule rule, DateTime local)
    {
        var (start, end) = (rule.StartTime, rule.EndTime);
        if (start == end) return local.Date;
        if (start < end || (rule.StartsOn(local.DayOfWeek) && TimeOnly.FromDateTime(local) >= start))
            return local.Date + start.ToTimeSpan();
        return local.Date.AddDays(-1) + start.ToTimeSpan();
    }

    /// <summary>Whether <paramref name="local"/> falls in the rule's window starting today or (past midnight) yesterday.</summary>
    public static bool Holds(ModeRule rule, DateTime local)
    {
        var time = TimeOnly.FromDateTime(local);
        var (start, end) = (rule.StartTime, rule.EndTime);
        if (start == end) return rule.StartsOn(local.DayOfWeek);
        if (start < end) return rule.StartsOn(local.DayOfWeek) && time >= start && time < end;
        return (rule.StartsOn(local.DayOfWeek) && time >= start)
            || (rule.StartsOn(local.AddDays(-1).DayOfWeek) && time < end);
    }

    /// <summary>
    /// The first rule start or end after <paramref name="now"/>, within a week, at which what the
    /// schedule shows changes — or null if it doesn't. Edges that change nothing are skipped: a rule
    /// shadowed by one above it, a rule handing over to another showing the same mode, a rule
    /// showing the default mode.
    /// </summary>
    public static DateTimeOffset? NextBoundary(ModeSchedule schedule, DateTimeOffset now, TimeZoneInfo zone)
    {
        var today = TimeZoneInfo.ConvertTime(now, zone).Date;
        var edges = new SortedSet<DateTimeOffset>();
        for (var offset = -1; offset <= 7; offset++)
        {
            var day = today.AddDays(offset);
            foreach (var rule in schedule.Rules.Where(r => r.StartsOn(day.DayOfWeek)))
            {
                // Equal times hold the whole calendar day (see Holds), so their edges are midnights
                var (start, end) = rule.StartTime == rule.EndTime
                    ? (day, day.AddDays(1))
                    : (day + rule.StartTime.ToTimeSpan(),
                       (rule.EndTime > rule.StartTime ? day : day.AddDays(1)) + rule.EndTime.ToTimeSpan());
                foreach (var local in new[] { start, end })
                {
                    var at = ToInstant(local, zone);
                    if (at > now) edges.Add(at);
                }
            }
        }

        var showing = Showing(schedule, TimeZoneInfo.ConvertTime(now, zone).DateTime);
        return edges.Cast<DateTimeOffset?>().FirstOrDefault(at =>
            Showing(schedule, TimeZoneInfo.ConvertTime(at!.Value, zone).DateTime) != showing);
    }

    /// <summary>
    /// What the schedule shows at <paramref name="local"/>, for spotting a change: a plain rule or
    /// the default by its mode, a rotating rule by itself and its window, since a new window
    /// starts the rotation over.
    /// </summary>
    private static (string? Mode, int? Rule, DateTime? Window) Showing(ModeSchedule schedule, DateTime local)
    {
        for (var r = 0; r < schedule.Rules.Count; r++)
        {
            var rule = schedule.Rules[r];
            if (!Holds(rule, local)) continue;
            return rule.Rotates ? (null, r, WindowStart(rule, local)) : (rule.Mode, null, null);
        }
        return (schedule.DefaultMode, null, null);
    }

    private const int MinutesPerDay = 24 * 60;

    /// <summary>
    /// The schedule across one household day, midnight to midnight: the rule holding each
    /// stretch (the first match wins, an overnight rule from the day before included) or the
    /// default mode, with adjacent stretches of the same rule merged. Overrides and quiet
    /// hours aren't shown — they're not part of the schedule.
    /// </summary>
    public static IReadOnlyList<ModeSpan> Day(ModeSchedule schedule, DateOnly day)
    {
        var cuts = new SortedSet<int> { 0, MinutesPerDay };
        foreach (var rule in schedule.Rules)
        {
            cuts.Add(Minutes(rule.StartTime));
            cuts.Add(Minutes(rule.EndTime));
        }

        var bounds = cuts.ToArray();
        var spans = new List<ModeSpan>();
        for (var i = 0; i < bounds.Length - 1; i++)
        {
            // No rule starts or ends inside a stretch, so its first minute speaks for all of it
            var local = day.ToDateTime(TimeOnly.MinValue).AddMinutes(bounds[i]);
            int? index = null;
            for (var r = 0; r < schedule.Rules.Count && index is null; r++)
                if (Holds(schedule.Rules[r], local)) index = r;
            if (spans.Count > 0 && spans[^1].Rule == index)
            {
                spans[^1] = spans[^1] with { End = Clock(bounds[i + 1]) };
                continue;
            }
            var modes = index is { } k ? schedule.Rules[k].Modes : [schedule.DefaultMode];
            spans.Add(new ModeSpan(Clock(bounds[i]), Clock(bounds[i + 1]), modes, index));
        }
        return spans;
    }

    private static int Minutes(TimeOnly time) => time.Hour * 60 + time.Minute;

    private static string Clock(int minutes) => $"{minutes / 60:00}:{minutes % 60:00}";

    /// <summary>
    /// A household wall-clock time as an instant. A time skipped by DST becomes the end of the gap
    /// (the first moment the clock is past it); a time the clocks pass twice is the first of the two.
    /// </summary>
    internal static DateTimeOffset ToInstant(DateTime local, TimeZoneInfo zone)
    {
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(unspecified))
        {
            // Gaps fall on whole minutes; step to the first wall-clock minute that exists
            unspecified = unspecified.AddTicks(-(unspecified.Ticks % TimeSpan.TicksPerMinute));
            while (zone.IsInvalidTime(unspecified)) unspecified = unspecified.AddMinutes(1);
        }
        var offset = zone.IsAmbiguousTime(unspecified)
            ? zone.GetAmbiguousTimeOffsets(unspecified).Max()
            : zone.GetUtcOffset(unspecified);
        return new DateTimeOffset(unspecified, offset);
    }
}
