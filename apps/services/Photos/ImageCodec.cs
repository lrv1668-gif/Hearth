using SkiaSharp;

namespace Photos;

/// <summary>
/// Decoding and storing photos as WebP — for uploads (<see cref="UploadStore"/>) and museum art
/// (<see cref="Art.ArtImageCache"/>). One image decodes at a time across both (<see cref="Gate"/>):
/// several full-size bitmaps at once could exhaust a Raspberry Pi's memory.
/// </summary>
public static class ImageCodec
{
    public const int FullMaxDim = 2560;
    public const int WebpQuality = 85;

    /// <summary>
    /// The most pixels an image may decode to (~160 MB as RGBA). A JPEG decodes scaled down,
    /// so only a huge one hits this; a PNG or WebP decodes at full size, and a small file can
    /// claim enormous dimensions — enough to exhaust a Raspberry Pi's memory.
    /// </summary>
    public const long MaxDecodedPixels = 40_000_000;

    /// <summary>Held around every <see cref="Decode"/> and the resizes that follow it.</summary>
    public static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary><paramref name="src"/> scaled to fit <paramref name="maxDim"/>, saved as WebP at <paramref name="path"/>.</summary>
    public static async Task SaveResizedAsync(SKBitmap src, int maxDim, string path)
    {
        var (w, h) = Scale(src.Width, src.Height, maxDim);
        using var resized = src.Resize(new SKImageInfo(w, h), SKSamplingOptions.Default);
        using var image   = SKImage.FromBitmap(resized);
        using var data    = image.Encode(SKEncodedImageFormat.Webp, WebpQuality);
        await File.WriteAllBytesAsync(path, data.ToArray());
    }

    /// <summary>
    /// Decodes upright and no bigger than it needs to be: JPEGs decode at the smallest size
    /// that still covers <see cref="FullMaxDim"/> (a 48 MP photo is ~190 MB at full size),
    /// and the EXIF orientation is applied — the WebP re-encode drops it, so a phone's
    /// portrait shot would otherwise be stored on its side. Throws <see cref="InvalidDataException"/>
    /// past <see cref="MaxDecodedPixels"/>.
    /// </summary>
    public static SKBitmap? Decode(byte[] bytes)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        if (codec is null) return null;

        var size = DecodeSize(codec);
        if ((long)size.Width * size.Height > MaxDecodedPixels)
            throw new InvalidDataException(
                $"Image is too large ({codec.Info.Width}×{codec.Info.Height}); the limit is {MaxDecodedPixels / 1_000_000} megapixels.");
        var decoded = SKBitmap.Decode(codec, codec.Info.WithSize(size.Width, size.Height));
        if (decoded is null) return null;

        var upright = Orient(decoded, codec.EncodedOrigin);
        if (!ReferenceEquals(upright, decoded)) decoded.Dispose();
        return upright;
    }

    /// <summary>
    /// The smallest size the codec can decode to (eighths, for JPEG) that still covers
    /// <see cref="FullMaxDim"/>; the resize to the stored sizes happens after.
    /// </summary>
    private static SKSizeI DecodeSize(SKCodec codec)
    {
        var target = Math.Min(FullMaxDim, Math.Max(codec.Info.Width, codec.Info.Height));
        for (var eighths = 1; eighths < 8; eighths++)
        {
            var size = codec.GetScaledDimensions(eighths / 8f);
            if (Math.Max(size.Width, size.Height) >= target) return size;
        }
        return codec.Info.Size;
    }

    /// <summary><paramref name="src"/> turned upright for its EXIF origin (itself when already upright).</summary>
    private static SKBitmap Orient(SKBitmap src, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft) return src;

        var sideways = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var (w, h) = sideways ? (src.Height, src.Width) : (src.Width, src.Height);
        var dst = new SKBitmap(new SKImageInfo(w, h, src.ColorType, src.AlphaType, src.ColorSpace));
        using var canvas = new SKCanvas(dst);
        // Canvas transforms apply last-first to the source pixels
        switch (origin)
        {
            case SKEncodedOrigin.TopRight: // mirrored
                canvas.Translate(w, 0);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.BottomRight: // upside down
                canvas.Translate(w, h);
                canvas.RotateDegrees(180);
                break;
            case SKEncodedOrigin.BottomLeft: // mirrored upside down
                canvas.Translate(0, h);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.LeftTop: // transposed
                canvas.RotateDegrees(90);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.RightTop: // needs a quarter turn clockwise
                canvas.Translate(w, 0);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightBottom: // transverse
                canvas.Translate(w, h);
                canvas.RotateDegrees(90);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.LeftBottom: // needs a quarter turn anticlockwise
                canvas.Translate(0, h);
                canvas.RotateDegrees(-90);
                break;
        }
        canvas.DrawBitmap(src, 0, 0, SKSamplingOptions.Default);
        return dst;
    }

    private static (int w, int h) Scale(int origW, int origH, int maxDim)
    {
        if (origW <= maxDim && origH <= maxDim) return (origW, origH);
        var scale = Math.Min((float)maxDim / origW, (float)maxDim / origH);
        return ((int)(origW * scale), (int)(origH * scale));
    }
}
