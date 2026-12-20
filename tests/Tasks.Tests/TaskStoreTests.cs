using System.Linq;
using Data.Abstractions;
using Hearth.TestUtilities;
using Microsoft.Extensions.Time.Testing;
using Tasks;
using Tasks.Records;

namespace Tasks.Tests;

public sealed class TaskStoreTests : IDisposable
{
    private readonly TempDatabase _db = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 10, 14, 9, 0, 0, TimeSpan.Zero));
    private readonly TaskStore _store;

    private DateTime Today => _time.GetUtcNow().UtcDateTime.Date;

    public TaskStoreTests()
    {
        _db.Migrate<TaskStore>();
        _store = new TaskStore(_db.Db, _time);
    }

    public void Dispose() => _db.Dispose();

    [Fact]
    public void Migrate_IndexesTasksBySeries()
    {
        var index = _db.Db.QueryOne(
            "SELECT sql FROM sqlite_master WHERE type = 'index' AND name = 'ix_lu_tasks_series'", r => r.GetString(0));

        Assert.Contains("series_id", index);
    }

    [Fact]
    public void Create_NonRecurring_AppearsInListWithoutSeries()
    {
        var created = _store.Create("Buy milk", null, null, null, null, null, null, null, null);

        Assert.Null(created.SeriesId);
        var listed = Assert.Single(_store.List());
        Assert.Equal("Buy milk", listed.Title);
        Assert.False(listed.Done);
    }

    [Fact]
    public void Update_MarksDone_KeepsFieldsSentBack()
    {
        var due = Today.AddDays(2);
        var created = _store.Create("Water plants", due, "09:00", "Ferns too", "Sam", null, null, null, null);

        var updated = _store.Update(created.Id, done: true, title: "Water plants", dueDate: due,
            dueTime: "09:00", description: "Ferns too", assignee: "Sam");

        Assert.NotNull(updated);
        Assert.True(updated!.Done);
        Assert.Equal("Water plants", updated.Title);
        Assert.Equal(due, updated.DueDate);
        Assert.Equal("Ferns too", updated.Description);
    }

    [Fact]
    public void Update_NullFields_ClearsThem()
    {
        var created = _store.Create("Water plants", Today.AddDays(2), "09:00",
            "Ferns too", "Sam", null, null, null, null);

        var updated = _store.Update(created.Id, done: false, title: "Water plants", dueDate: null,
            dueTime: null, description: null, assignee: null);

        Assert.NotNull(updated);
        Assert.Null(updated!.DueDate);
        Assert.Null(updated.DueTime);
        Assert.Null(updated.Description);
        Assert.Null(updated.Assignee);
        Assert.Null(Assert.Single(_store.List()).DueDate);
    }

    [Fact]
    public void Create_RecurringCountdownWithEndDate_GeneratesTheSeriesKeepingBoth()
    {
        var start = Today;
        var end = start.AddDays(4);

        var created = _store.Create("Trip", start, null, null, null, "day", 1, null, end, isCountdown: true);

        Assert.Equal(created.Id, created.SeriesId);
        var instances = _store.List().Where(t => t.SeriesId == created.SeriesId).ToList();
        Assert.Equal(5, instances.Count);
        Assert.All(instances, t =>
        {
            Assert.True(t.IsCountdown);
            Assert.Equal(end, t.RecurrenceEndDate);
        });
    }

    [Fact]
    public void Create_MonthlyOnThe31st_KeepsToTheLastDayOfShorterMonths()
    {
        var start = new DateTime(Today.Year + 1, 1, 31);

        var created = _store.Create("Rent", start, null, null, null, "month", 1, null, start.AddMonths(4));

        var days = _db.Db.Query(
            $"SELECT due_date FROM lu_tasks WHERE series_id = {created.Id} ORDER BY due_date",
            r => r.GetDateTime(0).Day).ToList();
        var february = DateTime.DaysInMonth(start.Year, 2);
        Assert.Equal([31, february, 31, 30, 31], days);
    }

    [Fact]
    public void List_MonthlySeriesNearingItsTail_ExtendsOnTheSeriesDayNotTheTailsClampedOne()
    {
        // The only undone instance left is February's, clamped from the 31st the series started on
        var january = new DateTime(Today.Year, 1, 31);
        var february = january.AddMonths(1);
        var created = _store.Create("Rent", january, null, null, null, "month", 1, null, null);
        _db.Db.NonQuery($"DELETE FROM lu_tasks WHERE series_id = {created.Id} AND date(due_date) > date('{february:o}')");
        _db.Db.NonQuery($"UPDATE lu_tasks SET done = 1 WHERE id = {created.Id}");

        _store.List();

        var march = _db.Db.QueryOne(
            $"SELECT due_date FROM lu_tasks WHERE series_id = {created.Id} AND date(due_date) > date('{february:o}') ORDER BY due_date",
            r => r.GetDateTime(0));
        Assert.Equal(new DateTime(january.Year, 3, 31), march);
    }

    [Fact]
    public void Create_IntervalThatNeverAdvances_GeneratesNothing()
    {
        var start = Today;

        var created = _store.Create("Stuck", start, null, null, null, "day", 0, null, null);

        Assert.Single(_store.List(), t => t.SeriesId == created.Id);
    }

    [Fact]
    public void List_DoneTasks_DropsDatedOnesOlderThanAYearAndKeepsUndatedOnes()
    {
        var today = Today;
        var recent = _store.Create("Recent", today.AddDays(-30), null, null, null, null, null, null, null);
        var old = _store.Create("Old", today.AddDays(-TaskStore.DoneHistoryDays - 30), null, null, null, null, null, null, null);
        var undated = _store.Create("Undated", null, null, null, null, null, null, null, null);
        var overdue = _store.Create("Overdue", today.AddDays(-TaskStore.DoneHistoryDays - 30), null, null, null, null, null, null, null);
        foreach (var task in new[] { recent, old, undated })
            _store.Update(task.Id, done: true, task.Title, task.DueDate, null, null, null);

        var titles = _store.List().Select(t => t.Title).ToList();

        // An undone task never ages out, however overdue
        Assert.Equal(["Overdue", "Recent", "Undated"], titles.Order());
        Assert.DoesNotContain(old.Title, titles);
    }

    [Fact]
    public void List_SeriesWithEndDateNearingTail_DoesNotExtendPastEnd()
    {
        var start = Today;
        var end = start.AddDays(10);
        var created = _store.Create("Course", start, null, null, null, "day", 1, null, end);

        // The tail is inside the 30-day extension window, so each List() considers extending it
        _store.List();
        var instances = _store.List().Where(t => t.SeriesId == created.SeriesId).ToList();

        Assert.Equal(11, instances.Count);
        Assert.All(instances, t => Assert.True(t.DueDate <= end));
    }

    [Fact]
    public void List_SeriesWithDoneTail_DoesNotRegenerateDoneDays()
    {
        var start = Today;
        var end = start.AddDays(10);
        var created = _store.Create("Course", start, null, null, null, "day", 1, null, end);
        // Ticking off the last few days leaves an earlier undone row as the tail
        _db.Db.NonQuery($"UPDATE lu_tasks SET done = 1 WHERE series_id = {created.Id} AND date(due_date) > date('{start.AddDays(7):o}')");

        var instances = _store.List().Where(t => t.SeriesId == created.SeriesId).ToList();

        Assert.Equal(11, instances.Count);
        Assert.Equal(instances.Count, instances.Select(t => t.DueDate).Distinct().Count());
    }

    [Fact]
    public void List_CalledInParallel_GeneratesEachDayOnce()
    {
        var start = Today;
        var created = _store.Create("Water plants", start, null, null, null, "day", 1, null, start.AddDays(20));
        // Back to just the root, so every List() below finds the series nearing its tail
        _db.Db.NonQuery($"DELETE FROM lu_tasks WHERE series_id = {created.Id} AND id <> series_id");

        Parallel.For(0, 8, i => _ = _store.List().ToList());

        var instances = _store.List().Where(t => t.SeriesId == created.SeriesId).ToList();
        Assert.Equal(21, instances.Count);
        Assert.Equal(instances.Count, instances.Select(t => t.DueDate).Distinct().Count());
    }

    [Fact]
    public void RepairSeries_DuplicateInstances_KeepsTheDoneOneElseTheOldest()
    {
        var start = Today;
        var created = _store.Create("Course", start, null, null, null, "day", 1, null, start.AddDays(2));
        // What overlapping List() calls left behind: a second copy of day 1 and of day 2,
        // where day 2's original is undone and the copy is done
        _db.Db.NonQuery($"""
            INSERT INTO lu_tasks (title, due_date, recurrence_unit, recurrence_interval, series_id, recurrence_end_date)
            SELECT title, due_date, recurrence_unit, recurrence_interval, series_id, recurrence_end_date
            FROM lu_tasks WHERE series_id = {created.Id} AND id <> series_id
            """);
        _db.Db.NonQuery($"UPDATE lu_tasks SET done = 1 WHERE id = (SELECT MAX(id) FROM lu_tasks WHERE date(due_date) = date('{start.AddDays(2):o}'))");

        _store.RepairSeries();

        var instances = _store.List().Where(t => t.SeriesId == created.SeriesId).OrderBy(t => t.DueDate).ToList();
        Assert.Equal(3, instances.Count);
        Assert.True(instances[2].Done);
    }

    [Fact]
    public void RepairSeries_LegacyInstancesMissingEndDate_BackfillsAndDropsOverrun()
    {
        var start = Today;
        var end = start.AddDays(2);
        var created = _store.Create("Course", start, null, null, null, "day", 1, null, end, isCountdown: true);
        // What the old generator left behind: instances without the end date or countdown
        // flag, plus one generated past the end
        _db.Db.NonQuery("UPDATE lu_tasks SET recurrence_end_date = NULL, is_countdown = 0 WHERE id <> series_id");
        _db.Db.NonQuery($"""
            INSERT INTO lu_tasks (title, due_date, recurrence_unit, recurrence_interval, series_id)
            VALUES ('Course', '{start.AddDays(5):o}', 'day', 1, {created.Id})
            """);

        _store.RepairSeries();

        var instances = _store.List().Where(t => t.SeriesId == created.SeriesId).ToList();
        Assert.Equal(3, instances.Count);
        Assert.All(instances, t =>
        {
            Assert.True(t.IsCountdown);
            Assert.Equal(end, t.RecurrenceEndDate);
        });
    }

    [Fact]
    public void Update_NonexistentId_ReturnsNull()
    {
        var updated = _store.Update(9999, done: true, title: "Missing", dueDate: null,
            dueTime: null, description: null, assignee: null);

        Assert.Null(updated);
    }

    [Fact]
    public void Delete_Single_RemovesOnlyThatTask()
    {
        var keep = _store.Create("Keep", null, null, null, null, null, null, null, null);
        var drop = _store.Create("Drop", null, null, null, null, null, null, null, null);

        _store.Delete(drop.Id);

        var titles = _store.List().Select(t => t.Title).ToList();
        Assert.Contains("Keep", titles);
        Assert.DoesNotContain("Drop", titles);
    }

    [Fact]
    public void Delete_WithSeries_RemovesAllInstances()
    {
        var start = Today;
        var created = _store.Create("Daily", start, null, null, null, "day", 1, null, start.AddDays(4));

        _store.Delete(created.Id, series: true);

        Assert.DoesNotContain(_store.List(), t => t.SeriesId == created.SeriesId);
    }

    [Fact]
    public void Delete_WithSeriesFromMidSeries_KeepsEarlierInstancesAndStopsTheSeries()
    {
        var start = Today;
        // No end date, so before the fix the horizon extension would regrow a year of instances
        var created = _store.Create("Daily", start, null, null, null, "day", 1, null, null);
        var third = _store.List().Single(t => t.SeriesId == created.SeriesId && t.DueDate == start.AddDays(2));

        _store.Delete(third.Id, series: true);

        var remaining = _store.List().Where(t => t.SeriesId == created.SeriesId)
            .Select(t => t.DueDate).OrderBy(d => d).ToList();
        Assert.Equal([start, start.AddDays(1)], remaining);
    }

    [Fact]
    public void Delete_LastInstanceOfSeriesWithEndDate_IsNotRegenerated()
    {
        var start = Today;
        var end = start.AddDays(10);
        var created = _store.Create("Course", start, null, null, null, "day", 1, null, end);
        var last = _store.List().Single(t => t.SeriesId == created.SeriesId && t.DueDate == end);

        _store.Delete(last.Id);

        // The tail is inside the 30-day extension window, so this List() extends the series
        var days = _store.List().Where(t => t.SeriesId == created.SeriesId).Select(t => t.DueDate).ToList();
        Assert.Equal(10, days.Count);
        Assert.DoesNotContain(end, days);
    }

    [Fact]
    public void Delete_LastInstanceOfOpenSeries_IsNotRegeneratedAndTheSeriesGoesOn()
    {
        var start = Today;
        var created = _store.Create("Daily", start, null, null, null, "day", 1, null, null);
        var last = _store.List().Where(t => t.SeriesId == created.SeriesId).MaxBy(t => t.DueDate)!;

        _store.Delete(last.Id);
        // Close enough to the old tail that List() extends the series past it
        _time.Advance(TimeSpan.FromDays(340));

        var days = _store.List().Where(t => t.SeriesId == created.SeriesId).Select(t => t.DueDate).ToList();
        Assert.DoesNotContain(last.DueDate, days);
        Assert.Contains(last.DueDate!.Value.AddDays(1), days);
        Assert.Contains(last.DueDate!.Value.AddDays(30), days);
        Assert.Equal(days.Count, days.Distinct().Count());
    }

    [Fact]
    public void Delete_LastUndoneInstanceBeforeDoneDays_IsNotRegenerated()
    {
        var start = Today;
        var created = _store.Create("Daily", start, null, null, null, "day", 1, null, null);
        var tail = _store.List().Where(t => t.SeriesId == created.SeriesId).Max(t => t.DueDate)!.Value;
        // The last two days ticked off ahead: the undone tail is the day before them
        _db.Db.NonQuery($"UPDATE lu_tasks SET done = 1 WHERE series_id = {created.Id} AND date(due_date) > date('{tail.AddDays(-2):o}')");
        var undoneTail = _store.List().Single(t => t.SeriesId == created.SeriesId && t.DueDate == tail.AddDays(-2));

        _store.Delete(undoneTail.Id);
        _time.Advance(TimeSpan.FromDays(340));

        var days = _store.List().Where(t => t.SeriesId == created.SeriesId).Select(t => t.DueDate).ToList();
        Assert.DoesNotContain(tail.AddDays(-2), days);
        Assert.Contains(tail.AddDays(1), days);
        Assert.Equal(days.Count, days.Distinct().Count());
    }

    /// <summary>A daily series from today for ten days, every day done but <paramref name="undone"/> (days from today).</summary>
    private TaskItem TenDaySeriesDoneExcept(params int[] undone)
    {
        var created = _store.Create("Course", Today, null, null, null, "day", 1, null, Today.AddDays(9));
        _db.Db.NonQuery($"UPDATE lu_tasks SET done = 1 WHERE series_id = {created.Id}");
        foreach (var day in undone)
            _db.Db.NonQuery($"UPDATE lu_tasks SET done = 0 WHERE series_id = {created.Id} AND date(due_date) = date('{Today.AddDays(day):o}')");
        return created;
    }

    private List<(DateTime Due, DateTime? End)> SeriesRows(long seriesId) =>
        _db.Db.Query($"SELECT due_date, recurrence_end_date FROM lu_tasks WHERE series_id = {seriesId} ORDER BY due_date",
            r => (r.GetDateTime(0), r.IsDBNull(1) ? (DateTime?)null : r.GetDateTime(1))).ToList();

    [Fact]
    public void Delete_LastUndoneInstanceWithDoneDaysAfter_KeepsTheEndDate()
    {
        // Undone on days 2 and 6, the rest (including days 7–9) done
        var created = TenDaySeriesDoneExcept(2, 6);
        var day6 = _store.List().Single(t => t.SeriesId == created.SeriesId && t.DueDate == Today.AddDays(6));

        _store.Delete(day6.Id);
        _store.List();

        var rows = SeriesRows(created.Id);
        Assert.Equal(9, rows.Count);
        Assert.DoesNotContain(Today.AddDays(6), rows.Select(r => r.Due));
        Assert.All(rows, r => Assert.Equal(Today.AddDays(9), r.End));
    }

    [Fact]
    public void Delete_LastUndoneInstanceThenUntickALaterDayAndRestart_LosesNoRow()
    {
        var created = TenDaySeriesDoneExcept(2, 6);
        var day6 = _store.List().Single(t => t.SeriesId == created.SeriesId && t.DueDate == Today.AddDays(6));

        _store.Delete(day6.Id);
        var day8 = _store.List().Single(t => t.SeriesId == created.SeriesId && t.DueDate == Today.AddDays(8));
        _store.Update(day8.Id, done: false, day8.Title, day8.DueDate, null, null, null);
        _store.RepairSeries();

        Assert.Contains(Today.AddDays(8), SeriesRows(created.Id).Select(r => r.Due));
    }

    [Fact]
    public void Delete_DoneInstanceMidSeries_KeepsTheEndDate()
    {
        // Only day 1 undone; day 4 is done history in the middle of the series
        var created = TenDaySeriesDoneExcept(1);
        var day4 = _store.List().Single(t => t.SeriesId == created.SeriesId && t.DueDate == Today.AddDays(4));

        _store.Delete(day4.Id);
        _store.List();

        var rows = SeriesRows(created.Id);
        Assert.Equal(9, rows.Count);
        Assert.DoesNotContain(Today.AddDays(4), rows.Select(r => r.Due));
        Assert.All(rows, r => Assert.Equal(Today.AddDays(9), r.End));
    }

    [Fact]
    public void Delete_DoneLastInstanceOfSeriesWithEndDate_IsNotRegenerated()
    {
        var created = TenDaySeriesDoneExcept(1, 2, 3, 4, 5, 6, 7, 8);
        var day9 = _store.List().Single(t => t.SeriesId == created.SeriesId && t.DueDate == Today.AddDays(9));

        _store.Delete(day9.Id);
        _store.List();

        var rows = SeriesRows(created.Id);
        Assert.Equal(9, rows.Count);
        Assert.DoesNotContain(Today.AddDays(9), rows.Select(r => r.Due));
    }

    [Fact]
    public void Delete_DoneLastInstanceOfFullyDoneOpenSeries_DoesNotReviveIt()
    {
        var created = _store.Create("Daily", Today, null, null, null, "day", 1, null, null);
        _db.Db.NonQuery($"UPDATE lu_tasks SET done = 1 WHERE series_id = {created.Id}");
        var lastId = _db.Db.Query($"SELECT id FROM lu_tasks WHERE series_id = {created.Id} ORDER BY due_date DESC LIMIT 1",
            r => r.GetInt64(0)).Single();

        _store.Delete(lastId);
        _time.Advance(TimeSpan.FromDays(340));
        _store.List();

        var undone = _db.Db.Query($"SELECT COUNT(*) FROM lu_tasks WHERE series_id = {created.Id} AND done = 0",
            r => r.GetInt64(0)).Single();
        Assert.Equal(0, undone);
    }

    [Fact]
    public void Delete_UndoneInstanceBeforeManyDoneDaysOfOpenSeries_LeavesTheSeriesOpen()
    {
        var created = _store.Create("Daily", Today, null, null, null, "day", 1, null, null);
        // Every day from day 2 done, and more done days past the year the series was generated for
        _db.Db.NonQuery($"UPDATE lu_tasks SET done = 1 WHERE series_id = {created.Id} AND date(due_date) >= date('{Today.AddDays(2):o}')");
        _db.Db.NonQueryBatch($"""
            INSERT INTO lu_tasks (title, done, due_date, recurrence_unit, recurrence_interval, series_id)
            VALUES ('Daily', 1, $due, 'day', 1, {created.Id})
            """, Enumerable.Range(366, 50).Select(d => (Action<System.Data.Common.DbCommand>)(cmd =>
                cmd.AddParam("$due", Today.AddDays(d).ToString("o")))));
        var day1 = _store.List().Single(t => t.SeriesId == created.SeriesId && t.DueDate == Today.AddDays(1));

        _store.Delete(day1.Id);
        _time.Advance(TimeSpan.FromDays(400));
        _store.List();

        var rows = SeriesRows(created.Id);
        Assert.All(rows, r => Assert.Null(r.End));
        Assert.DoesNotContain(Today.AddDays(-400 + 1), rows.Select(r => r.Due));
        // Still growing past the done days
        Assert.Contains(Today.AddDays(-400 + 416), rows.Select(r => r.Due));
    }

    [Fact]
    public void Delete_OnlyUndoneInstanceOfOpenSeries_TheSeriesGoesOn()
    {
        var created = _store.Create("Daily", Today, null, null, null, "day", 1, null, null);
        var tail = _store.List().Where(t => t.SeriesId == created.SeriesId).MaxBy(t => t.DueDate)!;
        _db.Db.NonQuery($"UPDATE lu_tasks SET done = 1 WHERE series_id = {created.Id} AND id <> {tail.Id}");

        _store.Delete(tail.Id);
        _time.Advance(TimeSpan.FromDays(340));
        _store.List();

        var days = SeriesRows(created.Id).Select(r => r.Due).ToList();
        Assert.DoesNotContain(tail.DueDate!.Value, days);
        Assert.Contains(tail.DueDate!.Value.AddDays(2), days);
    }

    [Fact]
    public void Delete_MidSeriesInstance_LeavesTheTailAndEndDateAlone()
    {
        var start = Today;
        var end = start.AddDays(10);
        var created = _store.Create("Course", start, null, null, null, "day", 1, null, end);
        var third = _store.List().Single(t => t.SeriesId == created.SeriesId && t.DueDate == start.AddDays(2));

        _store.Delete(third.Id);

        var instances = _store.List().Where(t => t.SeriesId == created.SeriesId).ToList();
        Assert.Equal(10, instances.Count);
        Assert.DoesNotContain(start.AddDays(2), instances.Select(t => t.DueDate));
        Assert.All(instances, t => Assert.Equal(end, t.RecurrenceEndDate));
    }

    [Fact]
    public void Delete_WithSeriesWhenEndingTheSeriesFails_KeepsTheInstances()
    {
        var start = Today;
        var created = _store.Create("Daily", start, null, null, null, "day", 1, null, start.AddDays(4));
        var third = _store.List().Single(t => t.SeriesId == created.SeriesId && t.DueDate == start.AddDays(2));
        // The second statement (ending the series) fails after the first (the delete) has run
        _db.Db.NonQuery("""
            CREATE TRIGGER fail_end BEFORE UPDATE OF recurrence_end_date ON lu_tasks
            BEGIN SELECT RAISE(ABORT, 'boom'); END
            """);

        Assert.ThrowsAny<System.Data.Common.DbException>(() => _store.Delete(third.Id, series: true));

        // Read the table directly: List() would regrow deleted rows from the unchanged end date
        var ids = _db.Db.Query($"SELECT id FROM lu_tasks WHERE series_id = {created.Id}", r => r.GetInt64(0));
        Assert.Contains(third.Id, ids);
        Assert.Equal(5, ids.Count());
    }
}
