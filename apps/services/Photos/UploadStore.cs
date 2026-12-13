using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Photos;

public sealed class UploadStore
{
    private static readonly HashSet<string> AllowedExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp" };

    private const int ThumbMaxDim = 400;

    private readonly string _uploadsDir;
    private readonly string _captionsPath;
    private readonly ConcurrentDictionary<string, UploadedPhoto> _index = new();
    private readonly ConcurrentDictionary<string, string> _captions = new();
    private readonly Lock _captionsFileLock = new();
    // Ids being written: claimed before the files exist and listed only once they do
    private readonly ConcurrentDictionary<string, byte> _saving = new();
    // A caption edit and a delete of the same photo don't interleave (a delete would come back)
    private readonly Lock _editLock = new();

    public UploadStore(IConfiguration config, ILogger<UploadStore> logger)
    {
        var dataPath = config["DATA_PATH"] ?? "/data";
        _uploadsDir = Path.Combine(dataPath, "uploads");
        Directory.CreateDirectory(_uploadsDir);

        _captionsPath = Path.Combine(dataPath, "captions.json");
        foreach (var (id, caption) in JsonFile.Read<Dictionary<string, string>>(_captionsPath, logger) ?? [])
            _captions[id] = caption;

        foreach (var file in Directory.EnumerateFiles(_uploadsDir))
        {
            var filename = Path.GetFileName(file);
            if (filename.EndsWith("_thumb.webp", StringComparison.OrdinalIgnoreCase)) continue;

            var id = Path.GetFileNameWithoutExtension(filename);
            _index[id] = MakeRecord(id);
        }
    }

    public bool IsAllowedExtension(string ext) => AllowedExtensions.Contains(ext);

    public async Task<UploadedPhoto?> SaveAsync(IFormFile file)
    {
        // One image decodes at a time (uploads and museum art alike): see ImageCodec.Gate
        await ImageCodec.Gate.WaitAsync();
        try
        {
            return await SaveOneAsync(file);
        }
        finally
        {
            ImageCodec.Gate.Release();
        }
    }

    private async Task<UploadedPhoto?> SaveOneAsync(IFormFile file)
    {
        byte[] bytes;
        await using (var stream = file.OpenReadStream())
        {
            bytes = new byte[file.Length];
            await stream.ReadExactlyAsync(bytes);
        }

        var id = Convert.ToHexString(SHA256.HashData(bytes))[..32].ToLowerInvariant();
        // Duplicate: already uploaded, or the same file being saved by a request right now
        if (_index.ContainsKey(id) || !_saving.TryAdd(id, 0)) return null;

        try
        {
            using var bitmap = ImageCodec.Decode(bytes)
                ?? throw new InvalidDataException("File could not be decoded as an image.");
            try
            {
                await ImageCodec.SaveResizedAsync(bitmap, ImageCodec.FullMaxDim, Path.Combine(_uploadsDir, $"{id}.webp"));
                await ImageCodec.SaveResizedAsync(bitmap, ThumbMaxDim, Path.Combine(_uploadsDir, $"{id}_thumb.webp"));
            }
            catch
            {
                TryDelete(Path.Combine(_uploadsDir, $"{id}.webp"));
                TryDelete(Path.Combine(_uploadsDir, $"{id}_thumb.webp"));
                throw;
            }

            // Listed only now its files exist
            var record = MakeRecord(id);
            _index[id] = record;
            return record;
        }
        finally
        {
            _saving.TryRemove(id, out _);
        }
    }

    public IReadOnlyCollection<UploadedPhoto> List() => _index.Values.ToList();

    public bool TryGetRandom(out UploadedPhoto? photo)
    {
        var all = _index.Values.ToList();
        if (all.Count == 0) { photo = null; return false; }
        photo = all[Random.Shared.Next(all.Count)];
        return true;
    }

    public bool Delete(string id)
    {
        lock (_editLock)
            if (!_index.TryRemove(id, out _)) return false;
        TryDelete(Path.Combine(_uploadsDir, $"{id}.webp"));
        TryDelete(Path.Combine(_uploadsDir, $"{id}_thumb.webp"));
        if (_captions.TryRemove(id, out _)) PersistCaptions();
        return true;
    }

    public bool SetCaption(string id, string? caption)
    {
        caption = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim();
        lock (_editLock)
        {
            if (!_index.ContainsKey(id)) return false;

            if (caption is null) _captions.TryRemove(id, out _);
            else _captions[id] = caption;

            _index[id] = MakeRecord(id);
        }
        PersistCaptions();
        return true;
    }

    private void PersistCaptions()
    {
        lock (_captionsFileLock)
        {
            JsonFile.Write(_captionsPath, _captions.ToDictionary());
        }
    }

    public string GetFilePath(string filename) => Path.Combine(_uploadsDir, filename);

    private static string UrlFor(string filename) => $"/photos/files/{filename}";

    private UploadedPhoto MakeRecord(string id) =>
        new(id, UrlFor($"{id}.webp"), UrlFor($"{id}_thumb.webp"), _captions.GetValueOrDefault(id));

    private static void TryDelete(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }
}

public record UploadedPhoto(string Id, string Url, string ThumbUrl, string? Caption);

public record BatchFileResult(string FileName, string Status, string? Error, UploadedPhoto? Photo);
