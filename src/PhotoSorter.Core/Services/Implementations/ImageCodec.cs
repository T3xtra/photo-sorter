using System;
using System.IO;
using System.Runtime.InteropServices;
using BitMiracle.LibTiff.Classic;
using SkiaSharp;

namespace PhotoSorter.Core.Services.Implementations;

/// <summary>
/// Image format detection, decoding and encoding shared by the decoders and thumbnail
/// generators. Uses SkiaSharp - the same codec library Avalonia renders with - plus LibTiff.NET
/// for TIFF, which Skia can't decode. All failures to read an image surface as
/// <see cref="InvalidDataException"/> (see <see cref="RecoverableImageErrors"/>).
/// </summary>
internal static class ImageCodec
{
    private const int FallbackJpegQuality = 95;

    /// <summary>
    /// Returns <paramref name="encoded"/> unchanged when Avalonia can decode its format natively,
    /// otherwise (e.g. TIFF) re-encodes it once as JPEG. Detection is by content, not file extension.
    /// </summary>
    public static byte[] EnsureDisplayable(byte[] encoded)
    {
        // Header-only parse: cheap, but still rejects non-images and broken headers here in Core,
        // where the failure is reported to the user (Roadmap Phase 16).
        using (var codec = SKCodec.Create(new MemoryStream(encoded)))
        {
            if (codec?.EncodedFormat is SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png
                or SKEncodedImageFormat.Webp or SKEncodedImageFormat.Bmp or SKEncodedImageFormat.Gif)
            {
                return encoded;
            }
        }

        // shortcut: JPEG drops alpha of transparent TIFFs; switch to PNG if that ever matters.
        using var bitmap = Decode(encoded, maxSize: null);
        return Encode(bitmap, SKEncodedImageFormat.Jpeg, FallbackJpegQuality);
    }

    /// <summary>Decodes and scales to fit within <paramref name="maxSize"/>×<paramref name="maxSize"/>, encoded as PNG.</summary>
    public static byte[] CreateThumbnailPng(byte[] encoded, int maxSize)
    {
        using var decoded = Decode(encoded, maxSize);

        var scale = Math.Min(1.0, (double)maxSize / Math.Max(decoded.Width, decoded.Height));
        if (scale >= 1.0)
        {
            return Encode(decoded, SKEncodedImageFormat.Png, 100);
        }

        var size = new SKImageInfo(
            Math.Max(1, (int)Math.Round(decoded.Width * scale)),
            Math.Max(1, (int)Math.Round(decoded.Height * scale)));
        using var resized = decoded.Resize(size, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear))
            ?? throw new InvalidDataException("Could not resize image.");
        return Encode(resized, SKEncodedImageFormat.Png, 100);
    }

    /// <summary>
    /// Decodes <paramref name="encoded"/>. With <paramref name="maxSize"/>, lets the JPEG decoder
    /// scale down while decoding (DCT scaling) - the result is at least that large, not exact.
    /// </summary>
    private static SKBitmap Decode(byte[] encoded, int? maxSize)
    {
        using var codec = SKCodec.Create(new MemoryStream(encoded));
        if (codec is null)
        {
            return DecodeTiff(encoded);
        }

        var dimensions = codec.Info.Size;
        if (maxSize is { } max && Math.Max(dimensions.Width, dimensions.Height) > max)
        {
            dimensions = codec.GetScaledDimensions((float)max / Math.Max(dimensions.Width, dimensions.Height));
        }

        var info = new SKImageInfo(dimensions.Width, dimensions.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
        var bitmap = new SKBitmap(info);
        var result = codec.GetPixels(info, bitmap.GetPixels());
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            bitmap.Dispose();
            throw new InvalidDataException($"Could not decode image: {result}.");
        }

        return bitmap;
    }

    private static SKBitmap DecodeTiff(byte[] encoded)
    {
        // Checked up front: LibTiff reports "not a TIFF" on stderr rather than just failing quietly.
        if (!IsTiff(encoded))
        {
            throw new InvalidDataException("Unknown image format.");
        }

        using var tiff = Tiff.ClientOpen("in-memory", "r", new MemoryStream(encoded), new TiffStream())
            ?? throw new InvalidDataException("Could not read TIFF.");

        var width = tiff.GetField(TiffTag.IMAGEWIDTH)?[0].ToInt() ?? 0;
        var height = tiff.GetField(TiffTag.IMAGELENGTH)?[0].ToInt() ?? 0;
        if (width <= 0 || height <= 0)
        {
            throw new InvalidDataException("TIFF has no valid dimensions.");
        }

        var raster = new int[checked(width * height)];
        if (!tiff.ReadRGBAImageOriented(width, height, raster, Orientation.TOPLEFT))
        {
            throw new InvalidDataException("Could not decode TIFF.");
        }

        // LibTiff packs each pixel as 0xAABBGGRR, i.e. R,G,B,A bytes in (little-endian) memory.
        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        Marshal.Copy(raster, 0, bitmap.GetPixels(), raster.Length);
        return bitmap;
    }

    private static bool IsTiff(byte[] bytes) =>
        bytes.Length >= 4
        && ((bytes[0] == 'I' && bytes[1] == 'I' && bytes[2] is 42 or 43 && bytes[3] == 0)
            || (bytes[0] == 'M' && bytes[1] == 'M' && bytes[2] == 0 && bytes[3] is 42 or 43));

    private static byte[] Encode(SKBitmap bitmap, SKEncodedImageFormat format, int quality)
    {
        using var data = bitmap.Encode(format, quality) ?? throw new InvalidDataException($"Could not encode {format}.");
        return data.ToArray();
    }
}
