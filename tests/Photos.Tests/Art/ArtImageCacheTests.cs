using System.Net;
using Hearth.TestUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Photos.Art;
using SkiaSharp;

namespace Photos.Tests.Art;

/// <summary><see cref="ArtImageCache"/> — museum images fetched once, shrunk and kept on disk.</summary>
public sealed class ArtImageCacheTests : IDisposable
{
    /// <summary>Answers every request with one JPEG, or a status, counting what was asked.</summary>
    private sealed class ImageHandler(byte[] image) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            lock (Requests) Requests.Add(request.RequestUri!);
            return Task.FromResult(new HttpResponseMessage(Status) { Content = new ByteArrayContent(image) });
        }
    }

    private readonly TempDirectory _data = new();
    private readonly ImageHandler _museum = new(Jpeg(3200, 2400));

    public void Dispose() => _data.Dispose();

    private static byte[] Jpeg(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.SteelBlue);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 80);
        return data.ToArray();
    }

    private ArtImageCache Cache() => new(
        new HttpClient(_museum),
        [new ArtInstituteProvider(new HttpClient()), new ClevelandProvider(new HttpClient())],
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["DATA_PATH"] = _data.Path }).Build(),
        NullLogger<ArtImageCache>.Instance);

    [Theory]
    [InlineData("aic-3a34f988-f779-2e96-1786-8945b6b9c87d", true)]
    [InlineData("cma-1967.19", true)]
    [InlineData("cma-1942.1112.a-b", true)]
    [InlineData("aic-874", false)]           // not an image id
    [InlineData("cma-..", false)]
    [InlineData("cma-a..b", false)]
    [InlineData("xyz-1967.19", false)]       // no such museum
    [InlineData("cma-1967.19/../x", false)]
    [InlineData("", false)]
    public void IsValidId_OnlyKnownMuseumsAndSafeKeys(string id, bool expected)
    {
        Assert.Equal(expected, Cache().IsValidId(id));
    }

    [Fact]
    public async Task GetPathAsync_FirstAsk_FetchesAndShrinksToWebp()
    {
        var path = await Cache().GetPathAsync("cma-1967.19");

        Assert.NotNull(path);
        Assert.Equal("cma-1967.19.webp", Path.GetFileName(path));
        using var stored = SKBitmap.Decode(path);
        Assert.Equal(ImageCodec.FullMaxDim, Math.Max(stored.Width, stored.Height));
        Assert.Equal("https://openaccess-cdn.clevelandart.org/1967.19/1967.19_print.jpg", _museum.Requests[0].ToString());
    }

    [Fact]
    public async Task GetPathAsync_AskedAgain_ServesTheStoredFile()
    {
        var cache = Cache();

        await cache.GetPathAsync("cma-1967.19");
        await cache.GetPathAsync("cma-1967.19");
        await Cache().GetPathAsync("cma-1967.19"); // after a restart, too

        Assert.Single(_museum.Requests);
    }

    [Fact]
    public async Task GetPathAsync_AskedAtOnce_FetchesOnce()
    {
        var cache = Cache();

        var paths = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => cache.GetPathAsync("cma-1967.19")));

        Assert.All(paths, Assert.NotNull);
        Assert.Single(_museum.Requests);
    }

    [Fact]
    public async Task GetPathAsync_MuseumRefuses_TriesTheNextSizeThenGivesUp()
    {
        _museum.Status = HttpStatusCode.NotFound;

        Assert.Null(await Cache().GetPathAsync("cma-1967.19"));
        Assert.Equal(2, _museum.Requests.Count); // print, then web
    }

    [Fact]
    public async Task GetPathAsync_InvalidId_FetchesNothing()
    {
        Assert.Null(await Cache().GetPathAsync("cma-../../etc"));
        Assert.Empty(_museum.Requests);
    }

    [Fact]
    public async Task GetPathAsync_PastTheLimit_EvictsTheLeastRecentlyUsed()
    {
        var folder = Path.Combine(_data.Path, "art");
        Directory.CreateDirectory(folder);
        for (var i = 0; i < ArtImageCache.MaxFiles; i++)
        {
            var file = Path.Combine(folder, $"cma-{i}.webp");
            await File.WriteAllBytesAsync(file, [0]);
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddHours(-i - 1));
        }

        await Cache().GetPathAsync("cma-1967.19");

        Assert.Equal(ArtImageCache.MaxFiles, Directory.GetFiles(folder, "*.webp").Length);
        Assert.False(File.Exists(Path.Combine(folder, $"cma-{ArtImageCache.MaxFiles - 1}.webp"))); // the oldest
        Assert.True(File.Exists(Path.Combine(folder, "cma-1967.19.webp")));
    }
}
