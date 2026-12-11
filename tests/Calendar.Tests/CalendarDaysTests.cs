using Calendar;
using Calendar.Records;

namespace Calendar.Tests;

public sealed class CalendarDaysTests
{
    private static readonly TimeZoneInfo Denver = TimeZoneInfo.FindSystemTimeZoneById("America/Denver");
    private static readonly DateOnly First = new(2026, 12, 1);
    private static readonly DateOnly Last  = new(2027, 1, 31);

    private static CalendarItem Item(string? start, string? end, bool allDay, string kind = "event") => new(
        Kind: kind, Id: "i", Title: "T", Description: null, Location: null,
        Start: start, End: end, IsAllDay: allDay, CalendarName: null, Provider: "google",
        IsCompleted: null, TaskListId: null, HtmlLink: null);

    private static List<string> Days(CalendarItem item, TimeZoneInfo? zone = null, DateOnly? first = null, DateOnly? last = null) =>
        CalendarDays.For(item, zone, first ?? First, last ?? Last);

    [Fact]
    public void For_AllDayWithExclusiveEnd_ListsEveryDayButTheEndDate()
    {
        // Friday to Sunday: Google ends it on the Monday
        var days = Days(Item("2026-12-11", "2026-12-14", allDay: true));

        Assert.Equal(["2026-12-11", "2026-12-12", "2026-12-13"], days);
    }

    [Fact]
    public void For_OneDayAllDay_ListsThatDay()
    {
        Assert.Equal(["2026-12-11"], Days(Item("2026-12-11", "2026-12-12", allDay: true)));
    }

    [Fact]
    public void For_AllDayWithNoEnd_ListsTheStartDay()
    {
        Assert.Equal(["2026-12-11"], Days(Item("2026-12-11", null, allDay: true)));
    }

    [Fact]
    public void For_AllDayEndNotAfterStart_ListsTheStartDay()
    {
        Assert.Equal(["2026-12-11"], Days(Item("2026-12-11", "2026-12-11", allDay: true)));
    }

    [Fact]
    public void For_TimedWithinOneDay_ListsThatDay()
    {
        var days = Days(Item("2026-12-11T09:00:00-07:00", "2026-12-11T10:00:00-07:00", allDay: false), Denver);

        Assert.Equal(["2026-12-11"], days);
    }

    [Fact]
    public void For_TimedAcrossMidnight_ListsBothDays()
    {
        var days = Days(Item("2026-12-11T22:00:00-07:00", "2026-12-12T02:00:00-07:00", allDay: false), Denver);

        Assert.Equal(["2026-12-11", "2026-12-12"], days);
    }

    [Fact]
    public void For_TimedEndingAtMidnight_StopsOnTheDayBefore()
    {
        var days = Days(Item("2026-12-11T20:00:00-07:00", "2026-12-12T00:00:00-07:00", allDay: false), Denver);

        Assert.Equal(["2026-12-11"], days);
    }

    [Fact]
    public void For_TimedWithNoEnd_ListsTheStartDay()
    {
        Assert.Equal(["2026-12-11"], Days(Item("2026-12-11T09:00:00-07:00", null, allDay: false), Denver));
    }

    [Fact]
    public void For_TimedRunningSeveralDays_ListsEachOne()
    {
        var days = Days(Item("2026-12-11T09:00:00-07:00", "2026-12-13T17:00:00-07:00", allDay: false), Denver);

        Assert.Equal(["2026-12-11", "2026-12-12", "2026-12-13"], days);
    }

    [Fact]
    public void For_TimedInAnotherZone_IsFiledUnderTheHouseholdDay()
    {
        // 23:30 in Denver on the 11th is already the 12th in UTC, and 15:30 on the 12th in Tokyo
        var item = Item("2026-12-12T06:30:00Z", "2026-12-12T06:45:00Z", allDay: false);

        Assert.Equal(["2026-12-11"], Days(item, Denver));
        Assert.Equal(["2026-12-12"], Days(item, TimeZoneInfo.Utc));
        Assert.Equal(["2026-12-12"], Days(item, TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo")));
    }

    [Fact]
    public void For_NoHouseholdZone_UsesTheTimesOwnOffset()
    {
        var item = Item("2026-12-11T23:30:00-07:00", "2026-12-12T00:30:00-07:00", allDay: false);

        Assert.Equal(["2026-12-11", "2026-12-12"], Days(item, zone: null));
    }

    [Fact]
    public void For_SpringForwardWeekend_CountsLocalDaysNotHours()
    {
        // Denver sprang forward on 2027-03-14: Sat 12:00 MST to Mon 00:00 MDT is two days
        var item = Item("2027-03-13T12:00:00-07:00", "2027-03-15T00:00:00-06:00", allDay: false);

        Assert.Equal(["2027-03-13", "2027-03-14"], CalendarDays.For(item, Denver, new(2027, 3, 1), new(2027, 3, 31)));
    }

    [Fact]
    public void For_FallBackNight_ListsBothDays()
    {
        // Denver fell back on 2026-11-01: 23:00 MDT on the 31st to 01:30 MST (the second 1 o'clock) on the 1st
        var item = Item("2026-10-31T23:00:00-06:00", "2026-11-01T01:30:00-07:00", allDay: false);

        Assert.Equal(["2026-10-31", "2026-11-01"], CalendarDays.For(item, Denver, new(2026, 10, 1), new(2026, 11, 30)));
    }

    [Fact]
    public void For_SpanLongerThanTheWindow_IsCutToTheWindow()
    {
        var days = Days(Item("2020-01-01", "2030-01-01", allDay: true), first: new(2026, 12, 9), last: new(2026, 12, 12));

        Assert.Equal(["2026-12-09", "2026-12-10", "2026-12-11", "2026-12-12"], days);
    }

    [Fact]
    public void For_RunningEventStartedBeforeTheWindow_StartsAtTheWindow()
    {
        var days = Days(Item("2026-11-20", "2026-12-03", allDay: true), first: new(2026, 12, 1), last: new(2026, 12, 31));

        Assert.Equal(["2026-12-01", "2026-12-02"], days);
    }

    [Fact]
    public void For_EventOutsideTheWindow_ListsNothing()
    {
        Assert.Empty(Days(Item("2027-06-01", "2027-06-02", allDay: true)));
    }

    [Fact]
    public void For_TaskWithDueDate_ListsThatDay()
    {
        Assert.Equal(["2026-12-15"], Days(Item("2026-12-15", null, allDay: true, kind: "task")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not a date")]
    public void For_UndatedOrUnreadableStart_ListsNothing(string? start)
    {
        Assert.Empty(Days(Item(start, null, allDay: true, kind: "task")));
        Assert.Empty(Days(Item(start, null, allDay: false)));
    }
}
