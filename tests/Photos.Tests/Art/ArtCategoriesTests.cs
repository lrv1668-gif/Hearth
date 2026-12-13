using Photos.Art;

namespace Photos.Tests.Art;

public sealed class ArtCategoriesTests
{
    [Fact]
    public void Parse_KnownIds_KeepsThemInListOrder()
    {
        var picked = ArtCategories.Parse("seascapes, flowers,nonsense");

        Assert.Equal(["seascapes", "flowers"], picked.Select(c => c.Id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nature,architecture")] // Unsplash's categories, not art's
    public void Parse_NoKnownIds_IsLandscapes(string? query)
    {
        Assert.Equal(["landscapes"], ArtCategories.Parse(query).Select(c => c.Id));
    }

    [Fact]
    public void All_IdsAreUnique()
    {
        Assert.Equal(ArtCategories.All.Length, ArtCategories.All.Select(c => c.Id).Distinct().Count());
    }

    [Fact]
    public void All_MatchTheFrontendsList()
    {
        // constants/photos.ts ART_CATEGORIES lists the same ids for Settings
        var photosTs = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "photos.ts"));
        foreach (var category in ArtCategories.All)
            Assert.Contains($"id: '{category.Id}'", photosTs, StringComparison.Ordinal);
    }
}
