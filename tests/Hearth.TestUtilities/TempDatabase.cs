using Data;

namespace Hearth.TestUtilities;

/// <summary>
/// Wraps a real <see cref="Database"/> backed by a throwaway SQLite file.
/// <c>Database</c> opens a fresh connection per query, so an in-memory DB
/// would not persist across calls — a temp file is required.
/// </summary>
public sealed class TempDatabase : IDisposable
{
    /// <summary>The SQLite file, for opening a second <see cref="Database"/> on it.</summary>
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"hearth-test-{Guid.NewGuid():N}.db");

    public Database Db { get; }

    public TempDatabase() => Db = new Database(Path);

    /// <summary>Runs the migrations embedded in <typeparamref name="TService"/>'s assembly, as the service does at startup.</summary>
    public void Migrate<TService>() => Db.Migrate(typeof(TService).Assembly);

    /// <summary>
    /// Every table's columns in order (name, type, not null, default, key) and every index, leaving
    /// out DbUp's journal — two databases with the same schema give the same list.
    /// </summary>
    public IReadOnlyList<string> Schema() =>
    [
        .. Db.Query("""
            SELECT m.name || '.' || c.name || ' ' || c.type || ' ' || c."notnull" || ' ' || IFNULL(c.dflt_value, '') || ' ' || c.pk
            FROM sqlite_master m, pragma_table_info(m.name) c
            WHERE m.type = 'table' AND m.name NOT IN ('SchemaVersions', 'sqlite_sequence')
            ORDER BY m.name, c.cid
            """, r => r.GetString(0)),
        .. Db.Query("SELECT 'index ' || name FROM sqlite_master WHERE type = 'index' AND sql IS NOT NULL ORDER BY name", r => r.GetString(0)),
    ];

    public void Dispose()
    {
        // WAL mode leaves -wal and -shm files beside the database
        foreach (var path in new[] { Path, Path + "-wal", Path + "-shm" })
            try { if (File.Exists(path)) File.Delete(path); } catch { /* best effort */ }
    }
}
