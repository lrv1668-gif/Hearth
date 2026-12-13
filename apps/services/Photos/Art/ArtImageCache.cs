using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Photos.Art;

/// <summary>
/// Museum images, fetched on first ask and kept as WebP under <c>DATA_PATH/art</c>, so the frame
/// loads them same-origin (the plate's ink picker reads their pixels, and /frame only takes
/// same-origin or Unsplash URLs) at a size a Raspberry Pi decodes easily — the museums' own can be
/// 3400 px or more. Built from the work's id alone, so a held photo whose file was evicted, or lost
/// with the volume, is fetched again. Keeps the <see cref="MaxFiles"/> most recently used.
/// </summary>
public sealed partial class ArtImageCache(
    HttpClient http,
    IEnumerable<IArtProvider> providers,
    IConfiguration config,
    ILogger<ArtImageCache> logger,
    TimeProvider? time = null)
{
    public const int MaxFiles = 200;
    /// <summary>Larger downloads are refused: a museum's print JPEG is a few MB.</summary>
    public const long MaxDownloadBytes = 40L * 1024 * 1024;

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly ConcurrentDictionary<string, Lazy<Task<string?>>> _fetching = new();
    private readonly Lock _evictLock = new();

    private string Folder => Path.Combine(config["DATA_PATH"] ?? "/data", "art");

    /// <summary>
    /// Whether <paramref name="id"/> names a work of a known museum: its prefix and a key that
    /// museum's image URLs can be built from. Nothing else reaches a path or a URL.
    /// </summary>
    public bool IsValidId(string id) => Provider(id) is not null;

    /// <summary>
    /// The stored image for <paramref name="id"/>, fetched and stored first if it isn't yet — one
    /// fetch per id however many ask at once. Null for an unknown id or when the museum can't supply it.
    /// </summary>
    public async Task<string?> GetPathAsync(string id, CancellationToken ct = default)
    {
        if (Provider(id) is not { } found) return null;
        var (provider, key) = found;
        var path = Path.Combine(Folder, $"{id}.webp");
        if (File.Exists(path))
        {
            Touch(path);
            return path;
        }

        // Not cancelled with the request that started it: others may be waiting on the same fetch
        var fetch = _fetching.GetOrAdd(id, _ => new Lazy<Task<string?>>(() => FetchAsync(provider, key, path)));
        try
        {
            return await fetch.Value.WaitAsync(ct);
        }
        finally
        {
            if (fetch.Value.IsCompleted) _fetching.TryRemove(new(id, fetch));
        }
    }

    /// <summary>Starts fetching <paramref name="id"/>'s image in the background, so it's ready when the frame asks.</summary>
    public void Warm(string id) => _ = GetPathAsync(id);


    private async Task<string?> FetchAsync(IArtProvider provider, string key, string path)
    {
        try
        {
            byte[]? bytes = null;
            foreach (var url in provider.ImageUrls(key))
            {
                bytes = await DownloadAsync(url);
                if (bytes is not null) break;
            }
            if (bytes is null)
            {
                logger.LogWarning("No image for {Id} from the museum", $"{provider.Prefix}-{key}");
                return null;
            }

            Directory.CreateDirectory(Folder);
            await ImageCodec.Gate.WaitAsync();
            try
            {
                using var bitmap = ImageCodec.Decode(bytes);
                if (bitmap is null)
                {
                    logger.LogWarning("The museum's image for {Id} couldn't be decoded", $"{provider.Prefix}-{key}");
                    return null;
                }
                // Written aside and moved, so a half-written file is never served
                var tmp = path + ".tmp";
                await ImageCodec.SaveResizedAsync(bitmap, ImageCodec.FullMaxDim, tmp);
                File.Move(tmp, path, overwrite: true);
            }
            finally
            {
                ImageCodec.Gate.Release();
            }
            Evict();
            return path;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Couldn't fetch the image for {Id}", $"{provider.Prefix}-{key}");
            return null;
        }
    }

    /// <summary>The image at <paramref name="url"/>, or null when the museum answers with an error or something too large.</summary>
    private async Task<byte[]?> DownloadAsync(Uri url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        // Museum firewalls may refuse a request with no User-Agent, which HttpClient doesn't send
        request.Headers.TryAddWithoutValidation("User-Agent", ArtInstituteProvider.UserAgent);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        if (!response.IsSuccessStatusCode) return null;
        if (response.Content.Headers.ContentLength > MaxDownloadBytes) return null;

        await using var stream = await response.Content.ReadAsStreamAsync();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk)) > 0)
        {
            if (buffer.Length + read > MaxDownloadBytes) return null;
            buffer.Write(chunk, 0, read);
        }
        return buffer.ToArray();
    }

    /// <summary>Marks a file used now, so <see cref="Evict"/> keeps the photos the frame is showing.</summary>
    private void Touch(string path)
    {
        try { File.SetLastWriteTimeUtc(path, _time.GetUtcNow().UtcDateTime); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* still served */ }
    }

    /// <summary>Deletes the least recently used images past <see cref="MaxFiles"/>.</summary>
    private void Evict()
    {
        lock (_evictLock)
        {
            var files = new DirectoryInfo(Folder).GetFiles("*.webp");
            if (files.Length <= MaxFiles) return;
            foreach (var file in files.OrderBy(f => f.LastWriteTimeUtc).Take(files.Length - MaxFiles))
            {
                try { file.Delete(); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    logger.LogWarning(ex, "Couldn't evict {File}", file.Name);
                }
            }
        }
    }

    /// <summary>The museum <paramref name="id"/> belongs to and its key there, or null when it's not a valid id.</summary>
    private (IArtProvider Provider, string Key)? Provider(string id)
    {
        var match = IdPattern().Match(id);
        if (!match.Success) return null;
        var provider = providers.FirstOrDefault(p => p.Prefix == match.Groups[1].Value);
        var key = match.Groups[2].Value;
        return provider is not null && provider.ImageUrls(key).Count > 0 ? (provider, key) : null;
    }

    [GeneratedRegex(@"^([a-z]{2,8})-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)$")]
    private static partial Regex IdPattern();
}
