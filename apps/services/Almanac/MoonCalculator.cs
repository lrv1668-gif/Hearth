namespace Almanac;

/// <summary>
/// The moon's phase from the mean synodic month counted on from a known new moon — accurate
/// to well under a day, which is all a phase name and an illumination percent need.
/// </summary>
public static class MoonCalculator
{
    public const double SynodicDays = 29.53059;

    private static readonly DateTimeOffset KnownNewMoon = new(2000, 1, 6, 18, 14, 0, TimeSpan.Zero);

    // Each name covers the phases below its bound; the eighths around each major phase take its name
    private static readonly (double Below, string Name)[] Names =
    [
        (0.0625, "New Moon"),
        (0.1875, "Waxing Crescent"),
        (0.3125, "First Quarter"),
        (0.4375, "Waxing Gibbous"),
        (0.5625, "Full Moon"),
        (0.6875, "Waning Gibbous"),
        (0.8125, "Last Quarter"),
        (0.9375, "Waning Crescent"),
        (double.PositiveInfinity, "New Moon"),
    ];

    /// <summary>The four major phases, as fractions of the synodic month.</summary>
    public static readonly IReadOnlyList<(double Phase, string Name)> Majors =
    [
        (0, "New Moon"),
        (0.25, "First Quarter"),
        (0.5, "Full Moon"),
        (0.75, "Last Quarter"),
    ];

    /// <summary>How far through the synodic month <paramref name="at"/> is: 0 new, 0.5 full, up to 1.</summary>
    public static double Phase(DateTimeOffset at)
    {
        var days = (at - KnownNewMoon).TotalDays;
        return ((days % SynodicDays) + SynodicDays) % SynodicDays / SynodicDays;
    }

    public static string Name(double phase) => Names.First(n => phase < n.Below).Name;

    /// <summary>The lit share of the disc, in whole percent.</summary>
    public static int Illumination(double phase) =>
        (int)Math.Round((1 - Math.Cos(2 * Math.PI * phase)) / 2 * 100, MidpointRounding.AwayFromZero);

    /// <summary>The soonest major phase at least a whole day away, and how many days off it is.</summary>
    public static (string Name, int Days) NextMajor(double phase) =>
        Majors
            .Select(m => (m.Name, Days: (int)Math.Round(DaysUntil(m.Phase, phase), MidpointRounding.AwayFromZero)))
            .Where(m => m.Days > 0)
            .MinBy(m => m.Days);

    /// <summary>The next four major phases after <paramref name="at"/>, soonest first — the lunar month ahead.</summary>
    public static IEnumerable<(string Name, double Phase, DateTimeOffset At)> Upcoming(DateTimeOffset at)
    {
        var phase = Phase(at);
        return Majors
            .Select(m =>
            {
                var days = DaysUntil(m.Phase, phase);
                // A major phase falling exactly now is a whole month off
                return (m.Name, m.Phase, At: at.AddDays(days == 0 ? SynodicDays : days));
            })
            .OrderBy(m => m.At);
    }

    private static double DaysUntil(double target, double phase) => (target - phase + 1) % 1 * SynodicDays;
}
