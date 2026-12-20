using Hearth.TestUtilities;
using Display;

namespace Display.Tests;

/// <summary>Display's Migrations/ against a database the last build before DbUp left behind.</summary>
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
            CREATE TABLE IF NOT EXISTS frame_settings (
                id          INTEGER  PRIMARY KEY CHECK (id = 1),
                theme       TEXT     NOT NULL,
                font        TEXT     NOT NULL,
                orientation TEXT     NOT NULL,
                left_ids    TEXT     NOT NULL,
                right_ids   TEXT     NOT NULL,
                split       INTEGER  NOT NULL,
                updated_at  DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
            )
            """);
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN ambient_position TEXT NOT NULL DEFAULT 'bottom-left'");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN photo_source TEXT NOT NULL DEFAULT 'unsplash'");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN photo_categories TEXT NOT NULL DEFAULT '[]'");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN width INTEGER NOT NULL DEFAULT 1600");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN height INTEGER NOT NULL DEFAULT 1200");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN photo_ids TEXT NOT NULL DEFAULT '[]'");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN photo_card TEXT NOT NULL DEFAULT 'full'");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN countdown_id INTEGER");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN note_title TEXT");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN note_body TEXT");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN photo_interval_minutes INTEGER NOT NULL DEFAULT 60");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN portrait_rotation INTEGER NOT NULL DEFAULT 90");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN text_size INTEGER NOT NULL DEFAULT 100");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN dithering TEXT NOT NULL DEFAULT 'hearth'");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN quiet_start TEXT");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN quiet_end TEXT");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN template TEXT NOT NULL DEFAULT 'columns'");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN slots TEXT NOT NULL DEFAULT '[]'");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN guest_title TEXT");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN guest_network TEXT");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN guest_password TEXT");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN guest_security TEXT NOT NULL DEFAULT 'WPA'");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN guest_notes TEXT");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN custom_theme TEXT");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN photo_brightness INTEGER NOT NULL DEFAULT 100");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN photo_contrast INTEGER NOT NULL DEFAULT 100");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN photo_saturation INTEGER NOT NULL DEFAULT 100");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN photo_sources TEXT NOT NULL DEFAULT '[]'");
        _legacy.Db.NonQuery("ALTER TABLE frame_settings ADD COLUMN art_categories TEXT NOT NULL DEFAULT '[]'");
        _legacy.Db.NonQuery("""
            CREATE TABLE IF NOT EXISTS home_settings (
                id         INTEGER  PRIMARY KEY CHECK (id = 1),
                latitude   REAL,
                longitude  REAL,
                name       TEXT,
                time_zone  TEXT,
                updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
            )
            """);
        _legacy.Db.NonQuery("ALTER TABLE home_settings ADD COLUMN units TEXT NULL");
        _legacy.Db.NonQuery("""
            CREATE TABLE IF NOT EXISTS household_settings (
                id          INTEGER  PRIMARY KEY CHECK (id = 1),
                rss_feeds   TEXT     NOT NULL DEFAULT '[]',
                train_stops TEXT     NOT NULL DEFAULT '[]',
                updated_at  DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
            )
            """);
        _legacy.Db.NonQuery("""
            CREATE TABLE IF NOT EXISTS mode_schedule (
                id           INTEGER  PRIMARY KEY CHECK (id = 1),
                default_mode TEXT     NOT NULL,
                rules        TEXT     NOT NULL,
                updated_at   DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
            )
            """);
        _legacy.Db.NonQuery("""
            CREATE TABLE IF NOT EXISTS mode_override (
                id         INTEGER  PRIMARY KEY CHECK (id = 1),
                mode       TEXT     NOT NULL,
                until      TEXT,
                photo_id   TEXT,
                updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
            )
            """);
        _legacy.Db.NonQuery("""
            CREATE TABLE IF NOT EXISTS frame_palette (
                id         INTEGER  PRIMARY KEY CHECK (id = 1),
                palette    TEXT     NOT NULL,
                updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
            )
            """);
        _legacy.Db.NonQuery("INSERT INTO frame_settings (id, theme, font, orientation, left_ids, right_ids, split, art_categories) VALUES (1, 'almanac', 'inter', 'portrait', '[]', '[]', 50, '[\"flowers\"]')");
        _legacy.Db.NonQuery("INSERT INTO home_settings (id, name, units) VALUES (1, 'Home', 'metric')");

        _legacy.Migrate<FrameSettingsStore>();
        _fresh.Migrate<FrameSettingsStore>();

        Assert.Equal("[\"flowers\"]", _legacy.Db.QueryOne("SELECT art_categories FROM frame_settings", r => r.GetString(0)));
        Assert.Equal("metric", _legacy.Db.QueryOne("SELECT units FROM home_settings", r => r.GetString(0)));
        Assert.Equal(_fresh.Schema(), _legacy.Schema());
    }
}
