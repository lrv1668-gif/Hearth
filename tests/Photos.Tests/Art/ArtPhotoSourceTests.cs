using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Photos.Art;
using ZiggyCreatures.Caching.Fusion;

namespace Photos.Tests.Art;

/// <summary><see cref="ArtPhotoSource"/> — a day's batch per category, kept to works that fit the panel.</summary>
public sealed class ArtPhotoSourceTests
{
    private sealed class FakeMuseum(string prefix, params ArtWork[] works) : IArtProvider
    {
        public string Prefix => prefix;
        public bool Down { get; set; }
        public List<string> Searched { get; } = [];

        public Task<IReadOnlyList<ArtWork>> SearchAsync(ArtCategory category, Random random, CancellationToken ct = default)
        {
            Searched.Add(category.Id);
            return Down ? throw new HttpRequestException("down") : Task.FromResult<IReadOnlyList<ArtWork>>(works);
        }

        public IReadOnlyList<Uri> ImageUrls(string key) => [new($"https://museum.invalid/{key}.jpg")];
    }

    private static ArtWork Work(string id, int width, int height) =>
        new(id, $"Work {id}", "Artist", "1900", "Museum", $"https://museum.invalid/{id}", width, height);

    private readonly FakeMuseum _aic = new("aic", Work("aic-wide", 1600, 1200), Work("aic-tall", 1200, 1600), Work("aic-square", 1000, 1000));
    private readonly FakeMuseum _cma = new("cma", Work("cma-wide", 3400, 2451));

    private ArtPhotoSource Source()
    {
        var museums = new IArtProvider[] { _aic, _cma };
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["DATA_PATH"] = Path.Combine(Path.GetTempPath(), $"hearth-art-{Guid.NewGuid():N}") })
            .Build();
        // The image warm-up fails fast against an unreachable host; these tests don't look at images
        var images = new ArtImageCache(new HttpClient(new Hearth.TestUtilities.ThrowingHttpMessageHandler()), museums, config, NullLogger<ArtImageCache>.Instance);
        return new ArtPhotoSource(new FusionCache(new FusionCacheOptions()), museums, images, NullLogger<ArtPhotoSource>.Instance, new Random(1));
    }

    [Theory]
    [InlineData(1600, 1200, "landscape", true)]
    [InlineData(1200, 1600, "portrait", true)]
    [InlineData(1200, 1600, "landscape", false)]
    [InlineData(1000, 1000, "landscape", false)] // square: a 4:3 panel would cut a quarter off
    [InlineData(3000, 1000, "landscape", false)] // a scroll: most of it cropped away
    [InlineData(0, 1000, "landscape", false)]
    public void Fits_WorkShape_KeepsThoseNearThePanels(int width, int height, string orientation, bool expected)
    {
        Assert.Equal(expected, ArtPhotoSource.Fits(width, height, orientation));
    }

    [Fact]
    public async Task GetRandomAsync_Landscape_PicksOnlyWorksThatFit()
    {
        var source = Source();

        var ids = new HashSet<string>();
        for (var i = 0; i < 20; i++)
            ids.Add((await source.GetRandomAsync(new PhotoSourceContext("landscape", "seascapes")))!.Id);

        Assert.Equal(["aic-wide", "cma-wide"], ids.Order());
    }

    [Fact]
    public async Task GetRandomAsync_ArtWork_CreditsItAndServesItFromThePhotosService()
    {
        var photo = await Source().GetRandomAsync(new PhotoSourceContext("portrait", "flowers"));

        Assert.NotNull(photo);
        Assert.Equal("aic-tall", photo.Id);
        Assert.Equal("/photos/art/aic-tall.webp", photo.Url);
        Assert.Equal("art", photo.Source);
        Assert.Equal(("Work aic-tall", "Artist", "1900", "Museum"), (photo.Title, photo.Artist, photo.Date, photo.Museum));
        Assert.Null(photo.PhotographerName);
    }

    [Fact]
    public async Task GetRandomAsync_SecondCall_ServesTheCachedBatch()
    {
        var source = Source();

        await source.GetRandomAsync(new PhotoSourceContext("landscape", "landscapes"));
        await source.GetRandomAsync(new PhotoSourceContext("landscape", "landscapes"));

        Assert.Single(_aic.Searched);
    }

    [Fact]
    public async Task GetRandomAsync_OneMuseumDown_UsesTheOther()
    {
        _aic.Down = true;

        var photo = await Source().GetRandomAsync(new PhotoSourceContext("landscape", "landscapes"));

        Assert.Equal("cma-wide", photo?.Id);
    }

    [Fact]
    public async Task GetRandomAsync_EveryMuseumDown_ReturnsNull()
    {
        _aic.Down = true;
        _cma.Down = true;

        Assert.Null(await Source().GetRandomAsync(new PhotoSourceContext("landscape", "landscapes")));
    }

    [Fact]
    public async Task GetRandomAsync_Excluded_SkipsTheShownWork()
    {
        var photo = await Source().GetRandomAsync(new PhotoSourceContext("landscape", "landscapes", ["aic-wide"]));

        Assert.Equal("cma-wide", photo?.Id);
    }
}
