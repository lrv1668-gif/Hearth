using Data.Abstractions;
using Data.Extensions;
using Hearth.TestUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace Data.Tests;

/// <summary>Database.Migrate, with the scripts in this project's Migrations/ folder.</summary>
public sealed class MigrateTests : IDisposable
{
    private readonly TempDatabase _tmp = new();

    public void Dispose() => _tmp.Dispose();

    private long Count(string sql) => _tmp.Db.QueryOne(sql, r => r.GetInt64(0));

    [Fact]
    public void Migrate_NewDatabase_RunsEveryScriptInNameOrder()
    {
        var ran = _tmp.Db.Migrate(typeof(MigrateTests).Assembly);

        Assert.Equal(["Data.Tests.Migrations.0001_create_widgets.sql", "Data.Tests.Migrations.0002_seed_widgets.sql"], ran);
        Assert.Equal("first", _tmp.Db.QueryOne("SELECT name FROM widgets", r => r.GetString(0)));
    }

    [Fact]
    public void Migrate_Twice_RunsEachScriptOnce()
    {
        _tmp.Db.Migrate(typeof(MigrateTests).Assembly);

        var ran = _tmp.Db.Migrate(typeof(MigrateTests).Assembly);

        Assert.Empty(ran);
        Assert.Equal(1, Count("SELECT COUNT(*) FROM widgets"));
    }

    [Fact]
    public void Migrate_ScriptFails_ThrowsAndRunsNothingAfterIt()
    {
        // 0001 creates widgets without IF NOT EXISTS
        _tmp.Db.NonQuery("CREATE TABLE widgets (id INTEGER PRIMARY KEY, name TEXT NOT NULL)");

        var error = Assert.Throws<InvalidOperationException>(() => _tmp.Db.Migrate(typeof(MigrateTests).Assembly));

        Assert.Contains("0001_create_widgets", error.Message);
        Assert.Equal(0, Count("SELECT COUNT(*) FROM widgets"));
        // Nothing was journaled: with the conflict gone, both scripts run
        _tmp.Db.NonQuery("DROP TABLE widgets");
        Assert.Equal(2, _tmp.Db.Migrate(typeof(MigrateTests).Assembly).Count);
    }

    [Fact]
    public void MigrateSqliteDatabase_MigratesTheRegisteredDatabase()
    {
        using var services = new ServiceCollection().AddKeyedSingleton<IDatabase>("test", _tmp.Db).BuildServiceProvider();

        services.MigrateSqliteDatabase("test", typeof(MigrateTests).Assembly);

        Assert.Equal(1, Count("SELECT COUNT(*) FROM widgets"));
    }
}
