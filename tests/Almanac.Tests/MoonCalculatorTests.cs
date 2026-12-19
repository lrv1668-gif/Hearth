namespace Almanac.Tests;

public class MoonCalculatorTests
{
    private static readonly DateTimeOffset KnownNewMoon = new(2000, 1, 6, 18, 14, 0, TimeSpan.Zero);

    private static DateTimeOffset IntoMonth(double fraction) =>
        KnownNewMoon.AddDays(MoonCalculator.SynodicDays * (12 + fraction));

    [Fact]
    public void Phase_AtKnownNewMoon_IsZeroAndNew()
    {
        var phase = MoonCalculator.Phase(KnownNewMoon);

        Assert.Equal(0, phase, 6);
        Assert.Equal("New Moon", MoonCalculator.Name(phase));
        Assert.Equal(0, MoonCalculator.Illumination(phase));
    }

    [Fact]
    public void Phase_HalfAMonthOn_IsFullAndFullyLit()
    {
        var phase = MoonCalculator.Phase(IntoMonth(0.5));

        Assert.Equal(0.5, phase, 6);
        Assert.Equal("Full Moon", MoonCalculator.Name(phase));
        Assert.Equal(100, MoonCalculator.Illumination(phase));
    }

    [Fact]
    public void Phase_BeforeTheKnownNewMoon_StaysInRange()
    {
        var phase = MoonCalculator.Phase(KnownNewMoon.AddDays(-MoonCalculator.SynodicDays * 0.25));

        Assert.Equal(0.75, phase, 6);
        Assert.Equal("Last Quarter", MoonCalculator.Name(phase));
    }

    [Theory]
    [InlineData(0.10, "Waxing Crescent")]
    [InlineData(0.40, "Waxing Gibbous")]
    [InlineData(0.60, "Waning Gibbous")]
    [InlineData(0.90, "Waning Crescent")]
    [InlineData(0.97, "New Moon")]
    public void Name_BetweenMajors_NamesTheEighth(double phase, string expected) =>
        Assert.Equal(expected, MoonCalculator.Name(phase));

    [Fact]
    public void NextMajor_WaxingCrescent_IsFirstQuarterDaysAway()
    {
        var (name, days) = MoonCalculator.NextMajor(0.1);

        Assert.Equal("First Quarter", name);
        Assert.Equal(4, days); // 0.15 of 29.53 days
    }

    [Fact]
    public void NextMajor_HoursFromAMajor_SkipsToTheOneAfter()
    {
        // Full in a few hours rounds to 0 days, so the next is a week off
        var (name, _) = MoonCalculator.NextMajor(0.499);

        Assert.Equal("Last Quarter", name);
    }

    [Fact]
    public void Upcoming_ListsFourMajorsSoonestFirstWithinAMonth()
    {
        var now = new DateTimeOffset(2026, 10, 19, 12, 0, 0, TimeSpan.Zero);

        var phases = MoonCalculator.Upcoming(now).ToList();

        Assert.Equal(4, phases.Select(p => p.Name).Distinct().Count());
        Assert.Equal(phases.OrderBy(p => p.At).Select(p => p.At), phases.Select(p => p.At));
        Assert.True(phases[0].At > now);
        Assert.True(phases[3].At - now <= TimeSpan.FromDays(MoonCalculator.SynodicDays));
    }

    [Fact]
    public void Upcoming_ExactlyAtNewMoon_PutsTheNextNewMoonAMonthOn()
    {
        var phases = MoonCalculator.Upcoming(KnownNewMoon).ToList();

        Assert.Equal("First Quarter", phases[0].Name);
        Assert.Equal("New Moon", phases[3].Name);
    }
}
