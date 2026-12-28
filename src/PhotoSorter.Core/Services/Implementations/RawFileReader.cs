using System.IO;
using ImageMagick;
using ImageMagick.Formats;

namespace PhotoSorter.Core.Services.Implementations;

/// <summary>
/// Reads camera RAW files through Magick.NET/LibRaw. Shared by <see cref="RawPreviewImageDecoder"/>
/// (full display) and <see cref="RawThumbnailGenerator"/> (thumbnail strip).
/// </summary>
internal static class RawFileReader
{
    private const uint DevelopedJpegQuality = 95;

    /// <summary>In-camera previews may be cropped by a few pixels compared to the sensor image.</summary>
    private const double FullSizeTolerance = 0.95;

    /// <summary>
    /// Returns the largest embedded preview (not the ~160x120 EXIF thumbnail), or null if the file
    /// has none. Only parses the file's metadata, so this takes milliseconds.
    /// </summary>
    /// <exception cref="InvalidDataException">The file is not a readable RAW file.</exception>
    public static byte[]? ReadPreview(string filePath) => Read(
        filePath,
        (image, stream, settings) => image.Ping(stream, settings),
        GetPreview);

    /// <summary>
    /// Whether the embedded preview has (nearly) the sensor's resolution. Many cameras only embed
    /// a small one, e.g. 1616x1080 in most 24 MP Sony ARW files.
    /// </summary>
    /// <exception cref="InvalidDataException">The file is not a readable RAW file.</exception>
    public static bool HasReducedPreview(string filePath) => Read(
        filePath,
        (image, stream, settings) => image.Ping(stream, settings),
        image =>
        {
            if (GetPreview(image) is not { } previewBytes)
            {
                return false;
            }

            var preview = new MagickImageInfo(previewBytes);
            return Math.Max(preview.Width, preview.Height) < Math.Max(image.Width, image.Height) * FullSizeTolerance;
        });

    /// <summary>Develops (demosaics) the sensor data at full resolution, encoded as JPEG. Takes about a second.</summary>
    /// <exception cref="InvalidDataException">The file is not a readable RAW file.</exception>
    public static byte[] Develop(string filePath) => Read(
        filePath,
        (image, stream, settings) => image.Read(stream, settings),
        image =>
        {
            if (GetPreview(image) is { } preview)
            {
                MatchTones(image, preview);
            }

            image.AutoOrient();
            image.Quality = DevelopedJpegQuality;
            return image.ToByteArray(MagickFormat.Jpeg);
        });

    /// <summary>
    /// LibRaw knows nothing of the camera's own processing, so its result can be far darker than the
    /// preview. Mapping each channel's histogram onto the preview's avoids a visible jump when
    /// the developed image replaces the preview.
    /// </summary>
    private static void MatchTones(MagickImage image, byte[] previewBytes)
    {
        using var preview = new MagickImage(previewBytes);
        using var previewPixels = preview.GetPixelsUnsafe();
        var target = CumulativeHistograms(previewPixels.ToByteArray(PixelMapping.RGB)!);

        using var pixels = image.GetPixelsUnsafe();
        var rgb = pixels.ToByteArray(PixelMapping.RGB)!;
        var source = CumulativeHistograms(rgb);
        for (var channel = 0; channel < 3; channel++)
        {
            var map = new byte[256];
            for (int value = 0, mapped = 0; value < 256; value++)
            {
                while (mapped < 255 && target[channel][mapped] < source[channel][value])
                {
                    mapped++;
                }

                map[value] = (byte)mapped;
            }

            for (var i = channel; i < rgb.Length; i += 3)
            {
                rgb[i] = map[rgb[i]];
            }
        }

        image.ImportPixels(rgb, new PixelImportSettings(image.Width, image.Height, StorageType.Char, PixelMapping.RGB));
    }

    /// <summary>Per RGB channel: the share of (sampled) pixels with at most the given value.</summary>
    private static double[][] CumulativeHistograms(byte[] rgb)
    {
        const int sampledPixels = 200_000;
        var pixelCount = rgb.Length / 3;
        var step = Math.Max(1, pixelCount / sampledPixels);
        var samples = (pixelCount + step - 1) / step;

        var result = new[] { new double[256], new double[256], new double[256] };
        for (var channel = 0; channel < 3; channel++)
        {
            var histogram = result[channel];
            for (var pixel = 0; pixel < pixelCount; pixel += step)
            {
                histogram[rgb[(pixel * 3) + channel]] += 1.0 / samples;
            }

            for (var value = 1; value < 256; value++)
            {
                histogram[value] += histogram[value - 1];
            }
        }

        return result;
    }

    private static byte[]? GetPreview(MagickImage image) => image.GetProfile("dng:thumbnail")?.ToByteArray();

    private static T Read<T>(string filePath, Action<MagickImage, Stream, MagickReadSettings> load, Func<MagickImage, T> convert)
    {
        // Dng is Magick's LibRaw reader, which detects the actual camera format from the content.
        var settings = new MagickReadSettings(new DngReadDefines { ReadThumbnail = true, UseCameraWhiteBalance = true })
        {
            Format = MagickFormat.Dng,
        };

        // A stream rather than the path: Magick interprets characters like "[", "%" and ":" in paths,
        // and missing/locked files surface as the usual .NET exceptions.
        using var stream = File.OpenRead(filePath);
        try
        {
            using var image = new MagickImage();
            load(image, stream, settings);
            return convert(image);
        }
        catch (MagickException ex)
        {
            throw new InvalidDataException($"Could not read RAW file: {filePath}", ex);
        }
    }
}
