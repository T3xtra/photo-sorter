using System;
using System.IO;
using System.Runtime.InteropServices;
using BitMiracle.LibTiff.Classic;
using ImageMagick;
using SkiaSharp;

namespace PhotoSorter.Core.Services.Implementations;

/// <summary>
/// Image format detection, decoding and encoding shared by the decoders and thumbnail
/// generators. Uses SkiaSharp - the same codec library Avalonia renders with - plus LibTiff.NET
/// for TIFF and Magick.NET for HEIC/AVIF & co., which Skia can't decode. All failures to read an image surface as
/// <see cref="InvalidDataException"/> (see <see cref="RecoverableImageErrors"/>).
/// </summary>
public static class ImageCodec
{
    private const int FallbackJpegQuality = 95;

    /// <summary>
    /// Returns <paramref name="encoded"/> unchanged when Avalonia can decode its format natively,
    /// otherwise (e.g. TIFF, HEIC) re-encodes it once as JPEG. Detection is by content, not file extension.
    /// </summary>
    internal static byte[] EnsureDisplayable(byte[] encoded)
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
    internal static byte[] CreateThumbnailPng(byte[] encoded, int maxSize)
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
    /// The result is upright, i.e. the orientation the camera noted in the file is applied.
    /// </summary>
    public static SKBitmap Decode(byte[] encoded, int? maxSize)
    {
        using var codec = SKCodec.Create(new MemoryStream(encoded));
        if (codec is null)
        {
            return IsTiff(encoded) ? DecodeTiff(encoded) : DecodeWithMagick(encoded);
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

        return ToUpright(bitmap, codec.EncodedOrigin);
    }

    /// <summary>Whether an image stored with this orientation has width and height swapped when upright.</summary>
    public static bool SwapsDimensions(SKEncodedOrigin origin) => origin >= SKEncodedOrigin.LeftTop;

    /// <summary>Returns <paramref name="bitmap"/> itself if already upright, otherwise a rotated copy (disposing the original).</summary>
    private static SKBitmap ToUpright(SKBitmap bitmap, SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.TopLeft)
        {
            return bitmap;
        }

        using (bitmap)
        {
            var (width, height) = SwapsDimensions(origin) ? (bitmap.Height, bitmap.Width) : (bitmap.Width, bitmap.Height);

            // Arguments: x' = a*x + b*y + c, y' = d*x + e*y + f. The origin names where the stored first row/column belongs.
            var matrix = origin switch
            {
                SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
                SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
                SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
                SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
                SKEncodedOrigin.RightTop => new SKMatrix(0, -1, width, 1, 0, 0, 0, 0, 1),
                SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, width, -1, 0, height, 0, 0, 1),
                SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, height, 0, 0, 1),
                _ => SKMatrix.Identity,
            };

            var upright = new SKBitmap(bitmap.Info.WithSize(width, height));
            using var canvas = new SKCanvas(upright);
            canvas.Clear(SKColors.Transparent);
            canvas.SetMatrix(matrix);
            canvas.DrawBitmap(bitmap, 0, 0);
            return upright;
        }
    }

    private static SKBitmap DecodeTiff(byte[] encoded)
    {
        using var tiff = Tiff.ClientOpen("in-memory", "r", new MemoryStream(encoded), new TiffStream())
            ?? throw new InvalidDataException("Could not read TIFF.");

        // LibTiff only applies flips; orientations 5-8 (rotated by 90 degrees) need Magick.
        if (tiff.GetField(TiffTag.ORIENTATION)?[0].ToInt() >= 5)
        {
            return DecodeWithMagick(encoded);
        }

        var width = tiff.GetField(TiffTag.IMAGEWIDTH)?[0].ToInt() ?? 0;
        var height = tiff.GetField(TiffTag.IMAGELENGTH)?[0].ToInt() ?? 0;
        if (width <= 0 || height <= 0)
        {
            throw new InvalidDataException("TIFF has no valid dimensions.");
        }

        var raster = new int[checked(width * height)];
        if (!tiff.ReadRGBAImageOriented(width, height, raster, BitMiracle.LibTiff.Classic.Orientation.TOPLEFT))
        {
            throw new InvalidDataException("Could not decode TIFF.");
        }

        // LibTiff packs each pixel as 0xAABBGGRR, i.e. R,G,B,A bytes in (little-endian) memory.
        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        Marshal.Copy(raster, 0, bitmap.GetPixels(), raster.Length);
        return bitmap;
    }

    private static SKBitmap DecodeWithMagick(byte[] encoded)
    {
        try
        {
            // Allowlist: Magick also reads scripts and vector formats, which must not be run from a photo folder.
            if (new MagickImageInfo(encoded).Format is not (MagickFormat.Heic or MagickFormat.Heif or MagickFormat.Avif
                or MagickFormat.Jxl or MagickFormat.Jp2 or MagickFormat.Ppm or MagickFormat.Tiff))
            {
                throw new InvalidDataException("Unknown image format.");
            }

            using var image = new MagickImage(encoded);
            image.AutoOrient();
            image.TransformColorSpace(ColorProfiles.SRGB);
            using var pixels = image.GetPixelsUnsafe();
            var rgba = pixels.ToByteArray(PixelMapping.RGBA) ?? throw new InvalidDataException("Image has no pixels.");

            var bitmap = new SKBitmap(new SKImageInfo((int)image.Width, (int)image.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
            Marshal.Copy(rgba, 0, bitmap.GetPixels(), rgba.Length);
            return bitmap;
        }
        catch (MagickException ex)
        {
            throw new InvalidDataException("Could not decode image.", ex);
        }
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
