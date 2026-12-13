using Photos.Art;

namespace Photos.Tests.Art;

/// <summary><see cref="ArtText"/> — museum fields made short enough for the frame's credit line.</summary>
public sealed class ArtTextTests
{
    [Theory]
    [InlineData("Water Lilies", "Water Lilies")]
    [InlineData("Landscape with a Windmill\r\n", "Landscape with a Windmill")]
    [InlineData("Cliffs on the Sea Coast: Small Beach, Sunrise (Falaise au bord de la mer)", "Cliffs on the Sea Coast: Small Beach, Sunrise")]
    [InlineData("Hamamatsu, from the series \"Fifty-three Stations of the Tokaido (Tokaido gojusan tsugi),\" also known as the Tokaido with Poem", "Hamamatsu")]
    [InlineData("(Untitled)", "(Untitled)")]
    [InlineData("", "Untitled")]
    [InlineData(null, "Untitled")]
    public void ShortTitle_MuseumTitle_DropsSeriesAndAsides(string? title, string expected)
    {
        Assert.Equal(expected, ArtText.ShortTitle(title));
    }

    [Fact]
    public void ShortTitle_LongTitle_CutsAtAWordWithAnEllipsis()
    {
        var title = "Fishing Boats with Hucksters Bargaining for Fish on a Stormy Afternoon off the Dutch Coast";

        var shortened = ArtText.ShortTitle(title);

        Assert.True(shortened.Length <= ArtText.MaxTitle + 1, shortened);
        Assert.EndsWith("…", shortened, StringComparison.Ordinal);
        Assert.StartsWith("Fishing Boats with Hucksters Bargaining for Fish on", shortened, StringComparison.Ordinal);
        Assert.DoesNotContain(" …", shortened, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Jacob van Ruisdael (Dutch, 1628/29–1682)", "Jacob van Ruisdael")]
    [InlineData("Jean Charles Cazin (French, 1841–1901)", "Jean Charles Cazin")]
    [InlineData("Claude Monet\nFrench, 1840–1926", "Claude Monet")]
    [InlineData("Unknown artist\nFlemish, active in Antwerp", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ArtistName_MuseumDisplay_KeepsTheNameAlone(string? display, string? expected)
    {
        Assert.Equal(expected, ArtText.ArtistName(display));
    }
}
