using System.Reflection;
using Data.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Data.Extensions;

public static class ServiceProviderExtensions
{
    /// <summary>
    /// Migrates the database registered under <paramref name="key"/> by
    /// <see cref="ServiceCollectionExtensions.AddSqliteDatabase"/> with the scripts embedded in
    /// <paramref name="scripts"/> (see <see cref="Database.Migrate"/>). Resolves the registered
    /// database rather than reopening <c>DB_PATH</c>, so a test's swapped-in database is the one
    /// migrated. Returns the scripts it ran.
    /// </summary>
    public static IReadOnlyList<string> MigrateSqliteDatabase(this IServiceProvider services, string key, Assembly scripts) =>
        services.GetRequiredKeyedService<IDatabase>(key) is Database db
            ? db.Migrate(scripts)
            : throw new InvalidOperationException($"The '{key}' database isn't a SQLite Database, so it can't be migrated");
}
