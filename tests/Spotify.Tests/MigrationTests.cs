using Hearth.TestUtilities;
using Spotify;

namespace Spotify.Tests;

/// <summary>Spotify's Migrations/ against a database the last build before DbUp left behind.</summary>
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
            CREATE TABLE IF NOT EXISTS spotify_tokens (
                id            INTEGER  PRIMARY KEY CHECK (id = 1),
                access_token  TEXT     NOT NULL,
                refresh_token TEXT     NOT NULL,
                expires_at    DATETIME NOT NULL
            )
            """);
        _legacy.Db.NonQuery("ALTER TABLE spotify_tokens ADD COLUMN scope TEXT");
        _legacy.Db.NonQuery("INSERT INTO spotify_tokens (id, access_token, refresh_token, expires_at, scope) VALUES (1, 'a', 'r', '2026-12-20', 'user-top-read')");

        _legacy.Migrate<SpotifyStore>();
        _fresh.Migrate<SpotifyStore>();

        Assert.Equal("user-top-read", _legacy.Db.QueryOne("SELECT scope FROM spotify_tokens", r => r.GetString(0)));
        Assert.Equal(_fresh.Schema(), _legacy.Schema());
    }
}
