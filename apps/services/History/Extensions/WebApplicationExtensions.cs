using System.Globalization;
using History.Records;
using ServiceDefaults;
using ZiggyCreatures.Caching.Fusion;

namespace History.Extensions;

public static class WebApplicationExtensions
{
    // Keyed by the date, so each day fetches its own; fail-safe rides out a failed refresh within it.
    private static readonly FusionCacheEntryOptions CacheOptions = new()
    {
        IsFailSafeEnabled = true,
        FailSafeMaxDuration = TimeSpan.FromHours(24),
        FactorySoftTimeout = HearthCache.SoftTimeout,
        EagerRefreshThreshold = HearthCache.EagerRefresh,
    };

    public static void InitializeWebAppForHistory(this WebApplication app)
    {
        app.AddHistoryEndpoints();
        app.MapHearthHealth("history");
    }

    private static void AddHistoryEndpoints(this WebApplication app)
    {
        // Today's events for the household's date, held until its local midnight.
        app.MapGet("/history/onthisday", async (
            IFusionCache cache, HistoryFetcher fetcher, HomeLocationClient home, TimeProvider clock, CancellationToken ct) =>
        {
            var now = clock.GetUtcNow();
            var zone = HouseholdDay.Zone((await home.GetAsync(ct)).TimeZone);
            var today = HouseholdDay.Today(now, zone);
            var date = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            var (events, error) = await Upstream.GetOr502Async(
                () => cache.GetOrSetAsync<IReadOnlyList<HistoryEvent>>(
                    $"onthisday:{date}",
                    (_, token) => fetcher.FetchAsync(today, token),
                    CacheOptions.Duplicate(HouseholdDay.NextMidnight(now, zone) - now),
                    ct).AsTask(),
                app.Logger, $"On this day for {date} from Wikipedia", "history fetch failed", ct);
            return error ?? Results.Ok(new OnThisDay(date, events!));
        });
    }
}
