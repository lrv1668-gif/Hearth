using Hearth.TestUtilities;
using Sports;

namespace Sports.Tests;

/// <summary>Sports's Migrations/ against a database the last build before DbUp left behind.</summary>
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
            CREATE TABLE IF NOT EXISTS followed_teams (
                league       TEXT    NOT NULL,
                team_id      TEXT    NOT NULL,
                abbreviation TEXT    NOT NULL,
                name         TEXT    NOT NULL,
                short_name   TEXT    NOT NULL,
                logo         TEXT    NULL,
                color        TEXT    NULL,
                position     INTEGER NOT NULL,
                PRIMARY KEY (league, team_id)
            )
            """);
        _legacy.Db.NonQuery("INSERT INTO followed_teams (league, team_id, abbreviation, name, short_name, position) VALUES ('nwsl', '1', 'POR', 'Portland Thorns', 'Thorns', 0)");

        _legacy.Migrate<FollowedTeamStore>();
        _fresh.Migrate<FollowedTeamStore>();

        Assert.Equal("Portland Thorns", _legacy.Db.QueryOne("SELECT name FROM followed_teams", r => r.GetString(0)));
        Assert.Equal(_fresh.Schema(), _legacy.Schema());
    }
}
