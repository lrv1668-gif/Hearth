using ServiceDefaults;
using Data.Abstractions;
using Rss.Records;

namespace Rss.Extensions;

public static class WebApplicationExtensions
{
    /// <summary>The most feeds one request may ask for — Settings → Dashboard holds at most 50.</summary>
    internal const int MaxFeeds = 50;

    /// <summary>The most articles per feed /rss/articles returns.</summary>
    internal const int MaxArticles = 50;

    public static void InitializeWebAppForRss(this WebApplication app)
    {
        // Articles used to be cached in their own table; FusionCache's L2 holds them now
        app.Services.GetRequiredKeyedService<IDatabase>("rss").NonQuery("DROP TABLE IF EXISTS rss_articles");
        app.AddRssEndpoints();
        app.MapHearthHealth("rss");
    }

    private static void AddRssEndpoints(this WebApplication app)
    {
        app.MapGet("/rss/articles", async (
            RssFeeds feeds, FeedUrlValidator validator, string[]? url, CancellationToken ct, int count = 10) =>
        {
            if (url is null || url.Length == 0)
                return Results.Ok(Array.Empty<FeedGroup>());
            if (TooMany(url) is { } tooMany) return tooMany;
            count = Math.Clamp(count, 1, MaxArticles);

            var pinned = await Task.WhenAll(url.Select(validator.ResolvePinnedAddressAsync));
            if (Disallowed(app, url, pinned) is { } rejected) return rejected;

            // Every feed at once: a slow one no longer delays the rest
            var fetched = await Task.WhenAll(url.Select((feedUrl, i) => feeds.GetAsync(feedUrl, pinned[i]!, ct)));

            var groups = url.Zip(fetched)
                .Where(f => f.Second is { Articles.Count: > 0 })
                .Select(f => new FeedGroup(
                    f.Second!.FeedTitle,
                    f.First,
                    f.Second.Articles
                        .OrderByDescending(a => a.PublishedAt, StringComparer.Ordinal)
                        .Take(count)
                        .ToList()))
                .ToList();

            return Results.Ok(groups);
        });

        // The frame's Headlines: newest stories across the feeds, held for the clock hour.
        app.MapGet("/rss/headlines", async (
            Headlines headlines, FeedUrlValidator validator, string[]? url, CancellationToken ct, int count = 8) =>
        {
            if (url is null || url.Length == 0)
                return Results.Ok(Array.Empty<Headline>());
            if (TooMany(url) is { } tooMany) return tooMany;

            var pinned = await Task.WhenAll(url.Select(validator.ResolvePinnedAddressAsync));
            if (Disallowed(app, url, pinned) is { } rejected) return rejected;

            var picked = await headlines.GetAsync(
                url.Zip(pinned, (u, p) => (u, p!)).ToList(), Math.Clamp(count, 1, Headlines.MaxCount), ct);
            return Results.Ok(picked);
        });
    }

    private static IResult? TooMany(string[] url) =>
        url.Length > MaxFeeds ? Results.BadRequest(new { error = $"at most {MaxFeeds} feeds per request" }) : null;

    private static IResult? Disallowed(WebApplication app, string[] url, System.Net.IPAddress?[] pinned)
    {
        for (var i = 0; i < url.Length; i++)
        {
            if (pinned[i] is not null) continue;
            app.Logger.LogError("Rejected disallowed RSS feed URL: {Url}", url[i]);
            return Results.BadRequest(new { error = $"invalid or disallowed feed url: {url[i]}" });
        }
        return null;
    }
}
