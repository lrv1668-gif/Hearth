using Hearth.TestUtilities;
using Tasks;

namespace Tasks.Tests;

/// <summary>Tasks's Migrations/ against a database the last build before DbUp left behind.</summary>
public sealed class MigrationTests : IDisposable
{
    private readonly TempDatabase _legacy = new();
    private readonly TempDatabase _fresh = new();

    public void Dispose()
    {
        _legacy.Dispose();
        _fresh.Dispose();
    }

    [Fact]
    public void Migrate_DatabaseFromBeforeDbUp_KeepsItsRowsAndMatchesANewOne()
    {
        // The schema the stores' old Migrate() built: the first CREATE TABLE, then each ALTER TABLE
        _legacy.Db.NonQuery("""
            CREATE TABLE IF NOT EXISTS lu_tasks (
                id         INTEGER  PRIMARY KEY AUTOINCREMENT,
                title      TEXT     NOT NULL,
                done       INTEGER  NOT NULL DEFAULT 0,
                due_date   DATETIME NULL,
                due_time   TEXT     NULL,
                created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
            )
            """);
        _legacy.Db.NonQuery("ALTER TABLE lu_tasks ADD COLUMN description TEXT NULL");
        _legacy.Db.NonQuery("ALTER TABLE lu_tasks ADD COLUMN assignee TEXT NULL");
        _legacy.Db.NonQuery("ALTER TABLE lu_tasks ADD COLUMN recurrence_unit TEXT NULL");
        _legacy.Db.NonQuery("ALTER TABLE lu_tasks ADD COLUMN recurrence_interval INTEGER NULL");
        _legacy.Db.NonQuery("ALTER TABLE lu_tasks ADD COLUMN recurrence_days TEXT NULL");
        _legacy.Db.NonQuery("ALTER TABLE lu_tasks ADD COLUMN series_id INTEGER NULL");
        _legacy.Db.NonQuery("ALTER TABLE lu_tasks ADD COLUMN recurrence_end_date DATETIME NULL");
        _legacy.Db.NonQuery("ALTER TABLE lu_tasks ADD COLUMN is_countdown BIT NOT NULL DEFAULT 0");
        _legacy.Db.NonQuery("CREATE INDEX IF NOT EXISTS ix_lu_tasks_series ON lu_tasks (series_id, due_date)");
        _legacy.Db.NonQuery("INSERT INTO lu_tasks (title, assignee, is_countdown) VALUES ('Water the ferns', 'Sam', 1)");

        _legacy.Migrate<TaskStore>();
        _fresh.Migrate<TaskStore>();

        Assert.Equal("Sam", _legacy.Db.QueryOne("SELECT assignee FROM lu_tasks WHERE title = 'Water the ferns'", r => r.GetString(0)));
        Assert.Equal(_fresh.Schema(), _legacy.Schema());
    }
}
