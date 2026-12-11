using ServiceDefaults;
using Quote.Records;
using ZiggyCreatures.Caching.Fusion;

namespace Quote.Extensions;

public static class WebApplicationExtensions
{
    private const string CacheKey = "quote";

    // Yesterday's quote beats an empty widget if ZenQuotes is down past midnight.
    private static readonly FusionCacheEntryOptions CacheOptions = new()
    {
        IsFailSafeEnabled = true,
        FailSafeMaxDuration = TimeSpan.FromHours(24),
        FactorySoftTimeout = HearthCache.SoftTimeout,
        // No eager refresh: one late in the day could fetch tomorrow's quote early (ZenQuotes'
        // day needn't match the household's) and redraw the frame mid-evening
    };

    public static void InitializeWebAppForQuote(this WebApplication app)
    {
        app.AddQuoteEndpoints();
        app.MapHearthHealth("quote");
    }

    private static void AddQuoteEndpoints(this WebApplication app)
    {
        // Held until the household's midnight, so the quote turns over with the day at home
        // rather than at UTC midnight (the afternoon in the Americas)
        app.MapGet("/quote", async (
            IFusionCache cache, QuoteFetcher fetcher, HomeLocationClient home, TimeProvider clock, CancellationToken ct) =>
        {
            var now = clock.GetUtcNow();
            var zone = HouseholdDay.Zone((await home.GetAsync(ct)).TimeZone);
            var options = CacheOptions.Duplicate(HouseholdDay.NextMidnight(now, zone) - now);

            var (quote, error) = await Upstream.GetOr502Async(
                () => cache.GetOrSetAsync<QuoteItem>(
                    CacheKey,
                    async (_, token) => await fetcher.FetchAsync(token)
                        ?? throw new InvalidOperationException("ZenQuotes returned no quote"),
                    options,
                    ct).AsTask(),
                app.Logger, "the daily quote from ZenQuotes", "quote fetch failed", ct);
            return error ?? Results.Ok(quote);
        });
    }
}
