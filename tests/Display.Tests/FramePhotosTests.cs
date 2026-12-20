using System.Net;
using Display.Records;
using Hearth.TestUtilities;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Display.Tests;

/// <summary><see cref="FramePhotos"/> — the one photo the panel, Settings' preview and /frame share.</summary>
public sealed class FramePhotosTests : IDisposable
{
    private const string Uploads = """
        [{"id":"u1","url":"/photos/files/u1.jpg","thumb_url":"/photos/files/u1_t.jpg","caption":"Lake"},
         {"id":"u2","url":"/photos/files/u2.jpg","thumb_url":"/photos/files/u2_t.jpg","caption":null},
         {"id":"u3","url":"/photos/files/u3.jpg","thumb_url":"/photos/files/u3_t.jpg","caption":null}]
        """;

    private static readonly FrameSettings Saved = new("almanac", "inter", "landscape", [], [], 50);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"hearth-photos-{Guid.NewGuid():N}");
    private readonly FakeHttpMessageHandler _photos = new(Unsplash("s1"));
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 10, 19, 12, 0, 0, TimeSpan.Zero));

    public FramePhotosTests() => _photos.ByPath["/photos/uploads"] = (HttpStatusCode.OK, Uploads);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* best effort */ }
    }

    private static string Unsplash(string id) =>
        $$"""{"id":"{{id}}","url":"https://images.unsplash.com/{{id}}","thumb_url":null,"description":null,"photographer_name":"Ana","unsplash_link":"https://unsplash.com/{{id}}","source":"unsplash"}""";

    private FramePhotos Holder(string? baseUrl = "http://photos/") => new(
        new PhotosClient(new HttpClient(_photos) { BaseAddress = baseUrl is null ? null : new Uri(baseUrl) }),
        _dir, _clock, NullLogger<FramePhotos>.Instance);

    private int RandomCalls => _photos.RequestUris.Count(u => u.AbsolutePath == "/photos/random");

    [Fact]
    public async Task Ambient_SameChoice_KeepsThePhoto()
    {
        var photos = Holder();
        var first = await photos.GetAsync(FrameModes.Ambient, Saved);
        _photos.ResponseJson = Unsplash("s2");

        Assert.Equal("s1", first?.Id);
        Assert.Equal("s1", (await photos.GetAsync(FrameModes.Ambient, Saved))?.Id);
        Assert.Equal(1, RandomCalls);
    }

    [Fact]
    public async Task Ambient_LookChange_KeepsThePhoto()
    {
        var photos = Holder();
        await photos.GetAsync(FrameModes.Ambient, Saved);
        _photos.ResponseJson = Unsplash("s2");

        var restyled = Saved with { Theme = "garden", Font = "lora", AmbientPosition = "top-right" };
        Assert.Equal("s1", (await photos.GetAsync(FrameModes.Ambient, restyled))?.Id);
    }

    [Fact]
    public async Task Ambient_ChoiceChange_PicksAgain()
    {
        var photos = Holder();
        await photos.GetAsync(FrameModes.Ambient, Saved);
        _photos.ResponseJson = Unsplash("s2");

        var picked = await photos.GetAsync(FrameModes.Ambient, Saved with { PhotoCategories = ["ocean"] });

        Assert.Equal("s2", picked?.Id);
        Assert.Contains("query=ocean", _photos.LastRequestUri!.Query);
    }

    [Fact]
    public async Task Ambient_Next_PicksAgain()
    {
        var photos = Holder();
        await photos.GetAsync(FrameModes.Ambient, Saved);
        _photos.ResponseJson = Unsplash("s2");

        Assert.Equal("s2", (await photos.GetAsync(FrameModes.Ambient, Saved, next: true))?.Id);
        Assert.Equal("s2", (await photos.GetAsync(FrameModes.Ambient, Saved))?.Id);
    }

    [Fact]
    public async Task Ambient_OlderThanMaxAge_PicksAgain()
    {
        var photos = Holder();
        await photos.GetAsync(FrameModes.Ambient, Saved);
        _photos.ResponseJson = Unsplash("s2");
        _clock.Advance(TimeSpan.FromMinutes(60));

        Assert.Equal("s2", (await photos.GetAsync(FrameModes.Ambient, Saved, maxAge: TimeSpan.FromMinutes(60)))?.Id);
    }

    [Fact]
    public async Task Ambient_YoungerThanMaxAge_KeepsThePhoto()
    {
        var photos = Holder();
        await photos.GetAsync(FrameModes.Ambient, Saved);
        _photos.ResponseJson = Unsplash("s2");
        _clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal("s1", (await photos.GetAsync(FrameModes.Ambient, Saved, maxAge: TimeSpan.FromMinutes(60)))?.Id);
    }

    [Fact]
    public async Task Ambient_HeldUploadDeleted_PicksAnother()
    {
        var photos = Holder();
        var local = Saved with { PhotoSource = "local" };
        var first = (await photos.GetAsync(FrameModes.Ambient, local))!;
        _photos.ByPath["/photos/uploads"] = (HttpStatusCode.OK, $"[{Upload(first.Id == "u1" ? "u2" : "u1")}]");

        var next = await photos.GetAsync(FrameModes.Ambient, local);

        Assert.NotNull(next);
        Assert.NotEqual(first.Id, next.Id);
    }

    [Fact]
    public async Task Photo_Album_NextMovesToAnotherPick()
    {
        var photos = Holder();
        var album = Saved with { PhotoIds = ["u1", "u2"] };
        var first = (await photos.GetAsync(FrameModes.Photo, album))!;

        Assert.Equal(first.Id, (await photos.GetAsync(FrameModes.Photo, album))?.Id);
        var next = await photos.GetAsync(FrameModes.Photo, album, next: true);
        Assert.Contains(next!.Id, new[] { "u1", "u2" });
        Assert.NotEqual(first.Id, next.Id);
    }

    [Fact]
    public async Task Photo_Pinned_BeatsTheAlbum()
    {
        var photo = await Holder().GetAsync(FrameModes.Photo, Saved with { PhotoIds = ["u1", "u2"] }, pinnedId: "u3");

        Assert.Equal("u3", photo?.Id);
        Assert.Equal("local", photo?.Source);
    }

    [Fact]
    public async Task Photo_NothingPicked_ShowsAmbientsPhoto()
    {
        var photos = Holder();
        var ambient = await photos.GetAsync(FrameModes.Ambient, Saved);

        Assert.Equal(ambient, await photos.GetAsync(FrameModes.Photo, Saved));
    }

    [Fact]
    public async Task Photo_AllPicksDeleted_ShowsAmbientsPhoto()
    {
        var photo = await Holder().GetAsync(FrameModes.Photo, Saved with { PhotoIds = ["gone"] });

        Assert.Equal("s1", photo?.Id);
    }

    [Fact]
    public async Task Held_SurvivesARestart()
    {
        await Holder().GetAsync(FrameModes.Ambient, Saved);
        _photos.ResponseJson = Unsplash("s2");

        Assert.Equal("s1", (await Holder().GetAsync(FrameModes.Ambient, Saved))?.Id);
    }

    [Fact]
    public async Task PhotosDown_KeepsTheHeldPhoto()
    {
        var photos = Holder();
        await photos.GetAsync(FrameModes.Ambient, Saved);
        _photos.Status = HttpStatusCode.InternalServerError;

        Assert.Equal("s1", (await photos.GetAsync(FrameModes.Ambient, Saved, next: true))?.Id);
    }

    [Fact]
    public async Task NoPhotosUrl_IsNull()
    {
        Assert.Null(await Holder(baseUrl: null).GetAsync(FrameModes.Ambient, Saved));
        Assert.Empty(_photos.RequestUris);
    }

    [Fact]
    public async Task Photo_Album_ShowsEveryPhotoBeforeRepeating()
    {
        var photos = Holder();
        var album = Saved with { PhotoIds = ["u1", "u2", "u3"] };
        var first = (await photos.GetAsync(FrameModes.Photo, album))!.Id;
        var second = (await photos.GetAsync(FrameModes.Photo, album, next: true))!.Id;
        var third = (await photos.GetAsync(FrameModes.Photo, album, next: true))!.Id;

        Assert.Equal(3, new[] { first, second, third }.Distinct().Count());
        Assert.NotEqual(third, (await photos.GetAsync(FrameModes.Photo, album, next: true))?.Id);
    }

    [Fact]
    public async Task Photo_Pin_KeepsTheAlbumsPass()
    {
        var photos = Holder();
        var album = Saved with { PhotoIds = ["u1", "u2", "u3"] };
        var first = (await photos.GetAsync(FrameModes.Photo, album))!.Id;
        var second = (await photos.GetAsync(FrameModes.Photo, album, next: true))!.Id;
        var third = new[] { "u1", "u2", "u3" }.Except([first, second]).Single();

        await photos.GetAsync(FrameModes.Photo, album, pinnedId: first);

        Assert.Equal(third, (await photos.GetAsync(FrameModes.Photo, album, next: true))?.Id);
    }

    [Fact]
    public async Task Ambient_Uploads_ShowEveryPhotoBeforeRepeating()
    {
        var photos = Holder();
        var local = Saved with { PhotoSource = "local" };
        var ids = new List<string>();
        for (var i = 0; i < 3; i++) ids.Add((await photos.GetAsync(FrameModes.Ambient, local, next: i > 0))!.Id);

        Assert.Equal(3, ids.Distinct().Count());
    }

    [Fact]
    public async Task Ambient_Unsplash_SkipsThePhotosShownThisPass()
    {
        var photos = Holder();
        await photos.GetAsync(FrameModes.Ambient, Saved);
        _photos.ResponseJson = Unsplash("s2");
        await photos.GetAsync(FrameModes.Ambient, Saved, next: true);
        _photos.ResponseJson = Unsplash("s3");
        await photos.GetAsync(FrameModes.Ambient, Saved, next: true);

        Assert.Contains("exclude=s1%2Cs2", _photos.LastRequestUri!.Query);
    }

    [Fact]
    public async Task Ambient_Unsplash_AShownPhotoBackStartsANewPass()
    {
        var photos = Holder();
        await photos.GetAsync(FrameModes.Ambient, Saved);
        _photos.ResponseJson = Unsplash("s2");
        await photos.GetAsync(FrameModes.Ambient, Saved, next: true);
        // Photos had none left to skip to
        _photos.ResponseJson = Unsplash("s1");
        await photos.GetAsync(FrameModes.Ambient, Saved, next: true);
        _photos.ResponseJson = Unsplash("s3");
        await photos.GetAsync(FrameModes.Ambient, Saved, next: true);

        Assert.Contains("exclude=s1&", _photos.LastRequestUri!.Query + "&");
    }

    [Fact]
    public async Task Pass_SurvivesARestart()
    {
        var album = Saved with { PhotoIds = ["u1", "u2", "u3"] };
        var first = (await Holder().GetAsync(FrameModes.Photo, album))!.Id;
        var second = (await Holder().GetAsync(FrameModes.Photo, album, next: true))!.Id;
        var third = (await Holder().GetAsync(FrameModes.Photo, album, next: true))!.Id;

        Assert.Equal(3, new[] { first, second, third }.Distinct().Count());
    }

    [Fact]
    public void Deal_GoesThroughEveryPhotoBeforeRepeating()
    {
        var from = new[] { "a", "b", "c", "d" }.Select(Uploaded).ToList();
        var shown = new List<string>();
        var random = new Random(7);
        string? current = null;
        var pass = new List<string>();
        for (var i = 0; i < 4; i++) pass.Add(current = FramePhotos.Deal(from, shown, current, random).Id);

        Assert.Equal(4, pass.Distinct().Count());
        Assert.NotEqual(current, FramePhotos.Deal(from, shown, current, random).Id);
        Assert.Single(shown);
    }

    [Fact]
    public void Deal_ForgetsPhotosNoLongerThere()
    {
        var shown = new List<string> { "a", "gone" };

        var picked = FramePhotos.Deal([Uploaded("a"), Uploaded("b")], shown, "a", new Random(1));

        Assert.Equal("b", picked.Id);
        Assert.Equal(["a", "b"], shown);
    }

    [Fact]
    public void Deal_NoPassYet_CountsThePhotoOnShow()
    {
        var picked = FramePhotos.Deal([Uploaded("a"), Uploaded("b")], [], "a", new Random(1));

        Assert.Equal("b", picked.Id);
    }

    [Theory]
    [InlineData("unsplash", 5, 0.01, "unsplash")]
    [InlineData("local", 0, 0.9, "local")]
    [InlineData("art", 0, 0.9, "art")]
    [InlineData("local,unsplash", 5, 0.49, "local")]     // an even split, however many uploads
    [InlineData("local,unsplash", 5, 0.51, "unsplash")]
    [InlineData("local,unsplash", 200, 0.49, "local")]
    [InlineData("local,unsplash", 200, 0.51, "unsplash")]
    [InlineData("local,unsplash", 0, 0.0, "unsplash")]   // no uploads: left out
    [InlineData("unsplash,art,local", 3, 0.2, "unsplash")]
    [InlineData("unsplash,art,local", 3, 0.5, "art")]
    [InlineData("unsplash,art,local", 3, 0.9, "local")]
    [InlineData("art,local", 0, 0.99, "art")]
    public void ResolveSource_SplitsTheTickedSourcesEvenly(string sources, int uploads, double random, string expected)
    {
        Assert.Equal(expected, FramePhotos.ResolveSource(sources.Split(','), uploads, random));
    }

    [Fact]
    public void AmbientKey_UploadsAndUnsplash_ReadsAsBoth()
    {
        // The key a held photo was saved with before sources could be several, so an upgrade keeps it
        var before = FramePhotos.AmbientKey(Saved with { PhotoSource = "both" });

        Assert.Equal(before, FramePhotos.AmbientKey(Saved with { PhotoSources = ["unsplash", "local"] }));
    }

    [Fact]
    public void AmbientKey_ArtCategories_CountOnlyWhileArtIsTicked()
    {
        var unsplash = Saved with { ArtCategories = ["flowers"] };
        var art = Saved with { PhotoSources = ["art"] };

        Assert.Equal(FramePhotos.AmbientKey(Saved), FramePhotos.AmbientKey(unsplash));
        Assert.NotEqual(FramePhotos.AmbientKey(art), FramePhotos.AmbientKey(art with { ArtCategories = ["flowers"] }));
    }

    [Fact]
    public async Task Ambient_Art_AsksForTheArtCategories()
    {
        _photos.ResponseJson = Art("aic-1");
        var saved = Saved with { PhotoSources = ["art"], ArtCategories = ["seascapes", "flowers"] };

        var photo = await Holder().GetAsync(FrameModes.Ambient, saved);

        var asked = _photos.RequestUris.Last(u => u.AbsolutePath == "/photos/random").Query;
        Assert.Contains("source=art", asked, StringComparison.Ordinal);
        Assert.Contains("query=seascapes%2Cflowers", asked, StringComparison.Ordinal);
        Assert.Equal("Claude Monet", photo?.Artist);
        Assert.Equal("Art Institute of Chicago", photo?.Museum);
    }

    [Fact]
    public void ArtQuery_NoCategories_IsLandscapes()
    {
        Assert.Equal("landscapes", FramePhotos.ArtQuery([]));
        Assert.Equal("seascapes,flowers", FramePhotos.ArtQuery(["seascapes", "flowers"]));
    }

    private static string Art(string id) =>
        $$"""{"id":"{{id}}","url":"/photos/art/{{id}}.webp","thumb_url":null,"description":null,"photographer_name":null,"unsplash_link":null,"source":"art","title":"Water Lilies","artist":"Claude Monet","date":"1906","museum":"Art Institute of Chicago","source_link":"https://www.artic.edu/artworks/16568"}""";

    [Fact]
    public void Query_NoCategories_IsNature()
    {
        Assert.Equal("nature", FramePhotos.Query([]));
        Assert.Equal("ocean,forest", FramePhotos.Query(["ocean", "forest"]));
    }

    private static readonly DateOnly Today = new(2026, 10, 19);

    [Fact]
    public async Task Daily_SameDay_KeepsThePhoto()
    {
        var photos = Holder();
        await photos.GetDailyAsync(Saved, Today);
        _photos.ResponseJson = Unsplash("s2");

        Assert.Equal("s1", (await photos.GetDailyAsync(Saved, Today))?.Id);
        Assert.Equal(1, RandomCalls);
    }

    [Fact]
    public async Task Daily_NextDay_PicksAgain()
    {
        var photos = Holder();
        await photos.GetDailyAsync(Saved, Today);
        _photos.ResponseJson = Unsplash("s2");

        Assert.Equal("s2", (await photos.GetDailyAsync(Saved, Today.AddDays(1)))?.Id);
    }

    [Fact]
    public async Task Daily_Next_PicksAgain()
    {
        var photos = Holder();
        await photos.GetDailyAsync(Saved, Today);
        _photos.ResponseJson = Unsplash("s2");

        Assert.Equal("s2", (await photos.GetDailyAsync(Saved, Today, next: true))?.Id);
        Assert.Equal("s2", (await photos.GetDailyAsync(Saved, Today))?.Id);
    }

    [Fact]
    public async Task Daily_ChoiceChange_PicksAgain()
    {
        var photos = Holder();
        await photos.GetDailyAsync(Saved, Today);
        _photos.ResponseJson = Unsplash("s2");

        Assert.Equal("s2", (await photos.GetDailyAsync(Saved with { PhotoCategories = ["ocean"] }, Today))?.Id);
    }

    [Fact]
    public async Task Daily_HeldApartFromAmbient()
    {
        var photos = Holder();
        await photos.GetAsync(FrameModes.Ambient, Saved);
        _photos.ResponseJson = Unsplash("s2");

        Assert.Equal("s2", (await photos.GetDailyAsync(Saved, Today))?.Id);
        Assert.Equal("s1", (await photos.GetAsync(FrameModes.Ambient, Saved))?.Id);
    }

    [Fact]
    public async Task Daily_Uploads_PicksOne()
    {
        var photo = await Holder().GetDailyAsync(Saved with { PhotoSource = "local" }, Today);

        Assert.Equal("local", photo?.Source);
        Assert.Equal(0, RandomCalls);
    }

    [Fact]
    public async Task Daily_SurvivesARestart()
    {
        await Holder().GetDailyAsync(Saved, Today);
        _photos.ResponseJson = Unsplash("s2");

        Assert.Equal("s1", (await Holder().GetDailyAsync(Saved, Today))?.Id);
    }

    [Fact]
    public async Task Daily_PhotosDown_KeepsYesterdays()
    {
        var photos = Holder();
        await photos.GetDailyAsync(Saved, Today);
        _photos.Status = HttpStatusCode.InternalServerError;

        Assert.Equal("s1", (await photos.GetDailyAsync(Saved, Today.AddDays(1)))?.Id);
    }

    [Fact]
    public async Task Daily_NoPhotosUrl_IsNull()
    {
        Assert.Null(await Holder(baseUrl: null).GetDailyAsync(Saved, Today));
        Assert.Empty(_photos.RequestUris);
    }

    [Fact]
    public void Today_IsTheHouseholdsDate()
    {
        var lateUtc = new DateTimeOffset(2026, 10, 20, 2, 0, 0, TimeSpan.Zero);
        var chicago = TimeZoneInfo.FindSystemTimeZoneById("America/Chicago");

        Assert.Equal(new DateOnly(2026, 10, 19), FramePhotos.Today(chicago, lateUtc));
        Assert.Equal(new DateOnly(2026, 10, 20), FramePhotos.Today(TimeZoneInfo.Utc, lateUtc));
    }

    [Fact]
    public async Task Browse_Unsplash_ExcludesTheShownAndHoldsNothing()
    {
        var photos = Holder();

        var picked = await photos.BrowseAsync(Saved, "portrait", ["s0", "s9"]);

        Assert.Equal("s1", picked?.Id);
        var query = Uri.UnescapeDataString(_photos.LastRequestUri!.Query);
        Assert.Contains("orientation=portrait", query);
        Assert.Contains("exclude=s0,s9", query);
        Assert.False(File.Exists(Path.Combine(_dir, "photos.json")));
    }

    [Fact]
    public async Task Browse_AfterThePanelsPick_LeavesItHeld()
    {
        var photos = Holder();
        await photos.GetAsync(FrameModes.Ambient, Saved);
        _photos.ResponseJson = Unsplash("s2");

        await photos.BrowseAsync(Saved, "landscape", []);

        Assert.Equal("s1", (await photos.GetAsync(FrameModes.Ambient, Saved))?.Id);
    }

    [Fact]
    public async Task Browse_Uploads_DealsOneNotShown()
    {
        var photos = Holder();

        var picked = await photos.BrowseAsync(Saved with { PhotoSources = ["local"] }, "landscape", ["u1", "u3"]);

        Assert.Equal("u2", picked?.Id);
        Assert.Equal(0, RandomCalls);
    }

    [Fact]
    public async Task Browse_Upload_CarriesItsCaptionAsTheDescription()
    {
        var picked = await Holder().BrowseAsync(Saved with { PhotoSources = ["local"] }, "landscape", ["u2", "u3"]);

        Assert.Equal("u1", picked?.Id);
        Assert.Equal("Lake", picked?.Description);
        Assert.Equal("local", picked?.Source);
    }

    [Fact]
    public async Task Browse_UploadsAllShown_StartsAPassOtherThanTheLast()
    {
        var photos = Holder();

        var picked = await photos.BrowseAsync(Saved with { PhotoSources = ["local"] }, "landscape", ["u1", "u2", "u3"]);

        Assert.NotEqual("u3", picked?.Id);
    }

    [Fact]
    public async Task Browse_Art_AsksForArtWithTheArtQuery()
    {
        var photos = Holder();

        await photos.BrowseAsync(Saved with { PhotoSources = ["art"] }, "landscape", []);

        var query = Uri.UnescapeDataString(_photos.LastRequestUri!.Query);
        Assert.Contains("source=art", query);
        Assert.Contains("query=landscapes", query);
    }

    [Fact]
    public async Task Browse_NoPhotosUrl_ReturnsNull() =>
        Assert.Null(await Holder(baseUrl: null).BrowseAsync(Saved, "landscape", []));

    private static UploadedPhoto Uploaded(string id) => new(id, $"/photos/files/{id}.jpg", null, null);

    private static string Upload(string id) =>
        $$"""{"id":"{{id}}","url":"/photos/files/{{id}}.jpg","thumb_url":null,"caption":null}""";
}
