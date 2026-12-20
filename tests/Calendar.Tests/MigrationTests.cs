using Hearth.TestUtilities;
using Calendar;

namespace Calendar.Tests;

/// <summary>Calendar's Migrations/ against a database the last build before DbUp left behind.</summary>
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
            CREATE TABLE IF NOT EXISTS calendar_tokens (
                provider      TEXT PRIMARY KEY,
                access_token  TEXT NOT NULL,
                refresh_token TEXT NOT NULL,
                expires_at    TEXT NOT NULL
            )
            """);
        _legacy.Db.NonQuery("""
            CREATE TABLE IF NOT EXISTS calendar_ics_feeds (
                id         TEXT PRIMARY KEY,
                name       TEXT NOT NULL,
                url        TEXT NOT NULL,
                created_at TEXT NOT NULL
            )
            """);
        _legacy.Db.NonQuery("INSERT INTO calendar_ics_feeds (id, name, url, created_at) VALUES ('f1', 'School', 'protected', '2026-12-20')");

        _legacy.Migrate<CalendarStore>();
        _fresh.Migrate<CalendarStore>();

        Assert.Equal("School", _legacy.Db.QueryOne("SELECT name FROM calendar_ics_feeds", r => r.GetString(0)));
        Assert.Equal(_fresh.Schema(), _legacy.Schema());
    }
}
