using Photos.Records;
using ServiceDefaults;
using ZiggyCreatures.Caching.Fusion;

namespace Photos.Art;

/// <summary>
/// Public-domain paintings and prints from museum open-access collections, for Ambient — no key.
/// Each pick draws one of the asked-for categories (the <c>query</c> param: comma-separated ids from
/// <see cref="ArtCategories"/>) and a work from its batch: a random page of each museum's results,
/// kept to the works that fit the panel's shape, cached for a day like Unsplash's.
/// </summary>
public sealed class ArtPhotoSource(
    IFusionCache cache,
    IEnumerable<IArtProvider> providers,
    ArtImageCache images,
    ILogger<ArtPhotoSource> logger,
    Random? random = null) : IPhotoSource
{
    public const string SourceKey = "art";
    public const int BatchSize = 60;

    /// <summary>
    /// How much longer than the panel a work may be (its long side over its short, the panel's way
    /// round): a 4:3 panel crops a 1.8:1 work to three quarters of its width, and keeps all of a
    /// square-ish one turned the wrong way out.
    /// </summary>
    public const double MinRatio = 1.1, MaxRatio = 1.8;

    private readonly Random _random = random ?? Random.Shared;

    // A day per batch; fail-safe keeps the last for a week while the museums are down
    private static readonly FusionCacheEntryOptions CacheOptions = new()
    {
        Duration = TimeSpan.FromHours(24),
        IsFailSafeEnabled = true,
        FailSafeMaxDuration = TimeSpan.FromDays(7),
        FailSafeThrottleDuration = TimeSpan.FromMinutes(5),
        FactorySoftTimeout = HearthCache.SoftTimeout,
        EagerRefreshThreshold = HearthCache.EagerRefresh,
    };

    public string Key => SourceKey;

    public async Task<PhotoResponse?> GetRandomAsync(PhotoSourceContext ctx, CancellationToken ct = default)
    {
        var categories = ArtCategories.Parse(ctx.Query);
        var category = categories[_random.Next(categories.Count)];
        var orientation = ctx.Orientation == "portrait" ? "portrait" : "landscape";
        try
        {
            var works = await cache.GetOrSetAsync<List<ArtWork>>(
                $"art:{category.Id}:{orientation}",
                async (_, token) => await FetchBatchAsync(category, orientation, token) is { Count: > 0 } batch
                    ? batch
                    // Thrown rather than cached, so an empty answer never sits there for a day
                    : throw new InvalidOperationException($"The museums returned no {category.Id} that fit a {orientation} frame"),
                CacheOptions,
                ct);
            var picked = PhotoPicker.Pick([.. works.Select(w => w.ToPhoto())], ctx.Exclude ?? [], _random);
            images.Warm(picked.Id);
            return picked;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Failed to fetch art from the museums");
            return null;
        }
    }

    /// <summary>
    /// Every museum's page for <paramref name="category"/>, kept to the works that <see cref="Fits"/>,
    /// shuffled and cut to <see cref="BatchSize"/>. A museum that can't be reached is left out; only
    /// when none answers does it throw, so fail-safe keeps the last batch.
    /// </summary>
    public async Task<List<ArtWork>> FetchBatchAsync(ArtCategory category, string orientation, CancellationToken ct)
    {
        var results = await Task.WhenAll(providers.Select(async p =>
        {
            try
            {
                return (Works: await p.SearchAsync(category, _random, ct), Error: (Exception?)null);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException && !ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Couldn't search {Museum} for {Category}", p.Prefix, category.Id);
                return (Works: (IReadOnlyList<ArtWork>)[], Error: ex);
            }
        }));
        if (results.Length > 0 && results.All(r => r.Error is not null))
            throw new HttpRequestException("No museum could be reached", results[0].Error);

        var works = results.SelectMany(r => r.Works).Where(w => Fits(w.Width, w.Height, orientation)).ToArray();
        _random.Shuffle(works);
        return [.. works.Take(BatchSize)];
    }

    /// <summary>Whether a <paramref name="width"/>×<paramref name="height"/> work suits a frame turned <paramref name="orientation"/>.</summary>
    public static bool Fits(int width, int height, string orientation)
    {
        if (width <= 0 || height <= 0) return false;
        var ratio = orientation == "portrait" ? (double)height / width : (double)width / height;
        return ratio is >= MinRatio and <= MaxRatio;
    }
}
