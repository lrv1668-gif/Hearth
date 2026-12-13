using Photos.Records;

namespace Photos;

public static class PhotoPicker
{
    /// <summary>
    /// One of <paramref name="photos"/> at random, other than <paramref name="exclude"/> — or, when
    /// that leaves none, any but the most recently shown (its last id), so a new pass doesn't repeat it.
    /// </summary>
    public static PhotoResponse Pick(IReadOnlyList<PhotoResponse> photos, IReadOnlyList<string> exclude, Random random)
    {
        var fresh = photos.Where(p => !exclude.Contains(p.Id)).ToList();
        if (fresh.Count == 0 && exclude.Count > 0) fresh = photos.Where(p => p.Id != exclude[^1]).ToList();
        if (fresh.Count == 0) fresh = [.. photos];
        return fresh[random.Next(fresh.Count)];
    }
}
