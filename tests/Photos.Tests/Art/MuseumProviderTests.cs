using System.Net;
using Hearth.TestUtilities;
using Photos.Art;

namespace Photos.Tests.Art;

/// <summary>The museum clients — their search answers mapped into <see cref="ArtWork"/>s, and their image URLs.</summary>
public sealed class MuseumProviderTests
{
    private static readonly ArtCategory Landscapes = ArtCategories.Parse("landscapes")[0];

    private const string AicPage = """
    {
      "pagination": { "total": 3, "total_pages": 1, "current_page": 1 },
      "data": [
        { "id": 874, "title": "Landscape", "artist_title": "Jean Charles Cazin",
          "artist_display": "Jean Charles Cazin (French, 1841–1901)", "date_display": "c. 1895",
          "image_id": "3a34f988-f779-2e96-1786-8945b6b9c87d", "thumbnail": { "width": 2829, "height": 2250 } },
        { "id": 23119, "title": "Village Among the Trees", "artist_title": null,
          "artist_display": "Unknown artist\nFlemish", "date_display": "c. 1560",
          "image_id": "1E452E34-3A2B-0DCA-35C3-C7236C612985", "thumbnail": { "width": 5898, "height": 4176 } },
        { "id": 1, "title": "No image", "image_id": null, "thumbnail": null }
      ]
    }
    """;

    private const string CmaPage = """
    {
      "info": { "total": 2 },
      "data": [
        { "accession_number": "1967.19", "title": "Landscape with a Windmill\r\n", "creation_date": "1646",
          "creators": [{ "description": "Jacob van Ruisdael (Dutch, 1628/29–1682)" }],
          "url": "https://clevelandart.org/art/1967.19",
          "images": { "web": { "width": "1239", "height": "893" }, "print": { "width": "3400", "height": "2451" } } },
        { "accession_number": "../etc", "title": "Bad key", "images": { "web": { "width": "10", "height": "10" } } }
      ]
    }
    """;

    [Fact]
    public async Task ArtInstitute_SearchAsync_MapsWorksWithAnImage()
    {
        var handler = new FakeHttpMessageHandler(AicPage);

        var works = await new ArtInstituteProvider(new HttpClient(handler)).SearchAsync(Landscapes, new Random(1));

        Assert.Equal(2, works.Count);
        var first = works[0];
        Assert.Equal("aic-3a34f988-f779-2e96-1786-8945b6b9c87d", first.Id);
        Assert.Equal(("Landscape", "Jean Charles Cazin", "c. 1895"), (first.Title, first.Artist, first.Date));
        Assert.Equal(ArtInstituteProvider.Museum, first.Museum);
        Assert.Equal("https://www.artic.edu/artworks/874", first.Link);
        Assert.Equal((2829, 2250), (first.Width, first.Height));
        // No artist_title, and an unknown maker in artist_display: no artist rather than "Unknown artist"
        Assert.Equal("aic-1e452e34-3a2b-0dca-35c3-c7236c612985", works[1].Id);
        Assert.Null(works[1].Artist);
    }

    [Fact]
    public async Task ArtInstitute_SearchAsync_NamesItselfAndAsksForPublicDomainOnly()
    {
        var handler = new FakeHttpMessageHandler(AicPage);

        await new ArtInstituteProvider(new HttpClient(handler)).SearchAsync(Landscapes, new Random(1));

        Assert.Equal(ArtInstituteProvider.UserAgent, handler.RequestHeaders[0]["AIC-User-Agent"]);
        // Its firewall answers 403 to a request with no User-Agent, which HttpClient doesn't send
        // (the fake joins a header's parts with commas: "Hearth,(self-hosted home dashboard)")
        Assert.StartsWith("Hearth", handler.RequestHeaders[0]["User-Agent"], StringComparison.Ordinal);
        Assert.Equal("https://api.artic.edu/api/v1/artworks/search", handler.LastRequestUri!.ToString());
    }

    [Fact]
    public async Task ArtInstitute_SearchAsync_ManyPages_ReadsARandomOne()
    {
        var handler = new FakeHttpMessageHandler(AicPage.Replace("\"total_pages\": 1", "\"total_pages\": 7", StringComparison.Ordinal));

        await new ArtInstituteProvider(new HttpClient(handler)).SearchAsync(Landscapes, new Random(3));

        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task ArtInstitute_SearchAsync_HttpError_Throws()
    {
        var handler = new FakeHttpMessageHandler("", HttpStatusCode.ServiceUnavailable);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => new ArtInstituteProvider(new HttpClient(handler)).SearchAsync(Landscapes, new Random(1)));
    }

    [Fact]
    public void ArtInstitute_ImageUrls_OnlyForAnImageId()
    {
        var provider = new ArtInstituteProvider(new HttpClient());

        Assert.Equal(
            "https://www.artic.edu/iiif/2/3a34f988-f779-2e96-1786-8945b6b9c87d/full/1686,/0/default.jpg",
            provider.ImageUrls("3a34f988-f779-2e96-1786-8945b6b9c87d")[0].ToString());
        Assert.Empty(provider.ImageUrls("123"));
    }

    [Fact]
    public async Task Cleveland_SearchAsync_MapsWorksAndTheirStringSizes()
    {
        var handler = new FakeHttpMessageHandler(CmaPage);

        var works = await new ClevelandProvider(new HttpClient(handler)).SearchAsync(Landscapes, new Random(1));

        var work = Assert.Single(works); // the bad accession number is left out
        Assert.Equal("cma-1967.19", work.Id);
        Assert.Equal(("Landscape with a Windmill", "Jacob van Ruisdael", "1646"), (work.Title, work.Artist, work.Date));
        Assert.Equal((3400, 2451), (work.Width, work.Height));
        Assert.Equal("https://clevelandart.org/art/1967.19", work.Link);
        Assert.Contains("cc0=1", handler.LastRequestUri!.Query, StringComparison.Ordinal);
        Assert.Contains("type=Painting", handler.LastRequestUri.Query, StringComparison.Ordinal);
    }

    [Fact]
    public void Cleveland_ImageUrls_PrintThenWeb_AndNoneForABadKey()
    {
        var provider = new ClevelandProvider(new HttpClient());

        Assert.Equal(
            ["https://openaccess-cdn.clevelandart.org/1967.19/1967.19_print.jpg", "https://openaccess-cdn.clevelandart.org/1967.19/1967.19_web.jpg"],
            provider.ImageUrls("1967.19").Select(u => u.ToString()));
        Assert.Empty(provider.ImageUrls(".."));
        Assert.Empty(provider.ImageUrls("a/b"));
    }
}
