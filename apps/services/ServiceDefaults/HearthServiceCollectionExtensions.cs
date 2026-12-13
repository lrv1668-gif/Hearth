using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

namespace ServiceDefaults;

public static class HearthServiceCollectionExtensions
{
    /// <summary>
    /// snake_case JSON for every endpoint. Deliberately no CORS: the browser reaches every
    /// service same-origin (Caddy in production, the Vite proxy in dev), so a cross-origin
    /// policy would only let other sites read and change household data.
    /// </summary>
    public static IServiceCollection AddHearthWebDefaults(this IServiceCollection services)
    {
        services.ConfigureHttpJsonOptions(opts =>
            opts.SerializerOptions.PropertyNamingPolicy = HearthJson.SnakeCaseLower.PropertyNamingPolicy);
        // GET /<service>/health (HearthHealth.MapHearthHealth); services add their own checks
        services.AddHealthChecks();
        // The clock every service takes its time from, so tests can swap in a FakeTimeProvider
        services.TryAddSingleton(TimeProvider.System);

        return services;
    }

    /// <summary>
    /// Configures Data Protection with keys persisted next to the service's DB_PATH,
    /// so protected values (e.g. OAuth tokens) survive container redeploys instead of
    /// being invalidated by the default ephemeral in-memory key store.
    /// </summary>
    public static IServiceCollection AddHearthDataProtection(this IServiceCollection services, string appName)
    {
        var dbPath = Environment.GetEnvironmentVariable("DB_PATH") ?? $"{appName}.db";
        var dbDir = Path.GetDirectoryName(Path.GetFullPath(dbPath))!;
        var keysDir = new DirectoryInfo(Path.Combine(dbDir, "keys"));

        services.AddDataProtection()
            .PersistKeysToFileSystem(keysDir)
            .SetApplicationName($"hearth-{appName}");

        return services;
    }
}
