using System.Globalization;
using Data.Abstractions;
using ServiceDefaults;
using Birds;
using Birds.Records;
using ZiggyCreatures.Caching.Fusion;

namespace Birds.Extensions;

public static class WebApplicationExtensions
{
    /// <summary>Per place and radius, so moving the home location doesn't serve the old place's birds.</summary>
    internal static string CacheKey(double lat, double lon, int radiusKm) =>
        string.Create(CultureInfo.InvariantCulture, $"birds:{lat:F3},{lon:F3},{radiusKm}");

    private static readonly FusionCacheEntryOptions CacheOptions = new()
    {
        Duration = TimeSpan.FromMinutes(60),
        IsFailSafeEnabled = true,
        FailSafeMaxDuration = TimeSpan.FromHours(24),
        FactorySoftTimeout = HearthCache.SoftTimeout,
        EagerRefreshThreshold = HearthCache.EagerRefresh,
    };

    public static void InitializeWebAppForBirds(this WebApplication app)
    {
        // Pre-FusionCache cache table — its contents are superseded by the distributed_cache table.
        app.Services.GetRequiredKeyedService<IDatabase>("birds").NonQuery("DROP TABLE IF EXISTS birds_cache");
        app.AddBirdsEndpoints();
        app.MapHearthHealth("birds");
    }

    private static void AddBirdsEndpoints(this WebApplication app)
    {
        app.MapGet("/birds/recent", async (IFusionCache cache, BirdsFetcher fetcher, HomeLocationClient home, IConfiguration config,
            CancellationToken ct) =>
        {
            if (config.RequireOrFail(
                    app.Logger,
                    _ => Results.Json(new { error = "birds not configured" }, statusCode: 503),
                    "EBIRD_API_KEY") is { } configError)
            {
                return configError;
            }
            if ((await home.GetAsync(ct)).Coordinates is not (var lat, var lon))
            {
                app.Logger.LogError("No home location. Set one in Settings → Home, or LATITUDE and LONGITUDE in the .env file.");
                return Results.Json(new { error = "birds not configured" }, statusCode: 503);
            }

            // RequireOrFail above guarantees this is present.
            var apiKey = config["EBIRD_API_KEY"]!;

            var radiusKm = config.GetValue("BIRDS_RADIUS_KM", 15);

            // Fail-safe serves the last good sightings when eBird is down; this only fails when nothing was ever cached.
            var (sightings, error) = await Upstream.GetOr502Async(
                () => cache.GetOrSetAsync<List<BirdSighting>>(
                    CacheKey(lat, lon, radiusKm), (_, token) => fetcher.FetchAsync(apiKey, lat, lon, radiusKm, token), CacheOptions, ct).AsTask(),
                app.Logger, "bird sightings from eBird", "birds fetch failed", ct);
            return error ?? Results.Ok(sightings);
        });
    }
}
