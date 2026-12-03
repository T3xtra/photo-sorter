using System;
using System.IO;
using BitMiracle.LibTiff.Classic;
using SkiaSharp;

namespace PhotoSorter.Tests;

/// <summary>Writes small solid-color test images in every format PhotoSorter must read.</summary>
internal static class TestImages
{
    public static byte[] Encode(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(new SKColor(100, 149, 237));
        using var data = bitmap.Encode(format, 90) ?? throw new NotSupportedException($"Skia can't encode {format}.");
        return data.ToArray();
    }

    /// <summary>Writes a test image by extension: .png, .jpg/.jpeg, .webp, .bmp, .tif/.tiff.</summary>
    public static void Write(string path, int width, int height)
    {
        var bytes = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => Encode(width, height, SKEncodedImageFormat.Png),
            ".jpg" or ".jpeg" => Encode(width, height, SKEncodedImageFormat.Jpeg),
            ".webp" => Encode(width, height, SKEncodedImageFormat.Webp),
            ".bmp" => Bmp(width, height),
            ".tif" or ".tiff" => Tiff(width, height),
            var other => throw new NotSupportedException($"Unsupported test extension {other}."),
        };
        File.WriteAllBytes(path, bytes);
    }

    public static (int Width, int Height, SKEncodedImageFormat Format) Inspect(byte[] encoded)
    {
        using var codec = SKCodec.Create(new MemoryStream(encoded)) ?? throw new InvalidDataException("Not decodable by Skia.");
        return (codec.Info.Width, codec.Info.Height, codec.EncodedFormat);
    }

    /// <summary>24-bit uncompressed BMP; Skia can decode BMP but not encode it.</summary>
    private static byte[] Bmp(int width, int height)
    {
        var rowSize = ((width * 3) + 3) & ~3;
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((byte)'B');
        w.Write((byte)'M');
        w.Write(54 + (rowSize * height));
        w.Write(0);
        w.Write(54);
        w.Write(40);
        w.Write(width);
        w.Write(height);
        w.Write((short)1);
        w.Write((short)24);
        w.Write(new byte[24]); // no compression, default sizes/resolution/palette
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                w.Write([(byte)237, (byte)149, (byte)100]); // BGR
            }

            w.Write(new byte[rowSize - (width * 3)]);
        }

        return ms.ToArray();
    }

    private static byte[] Tiff(int width, int height)
    {
        using var ms = new MemoryStream();
        using (var tiff = BitMiracle.LibTiff.Classic.Tiff.ClientOpen("test", "w", ms, new TiffStream()))
        {
            tiff.SetField(TiffTag.IMAGEWIDTH, width);
            tiff.SetField(TiffTag.IMAGELENGTH, height);
            tiff.SetField(TiffTag.SAMPLESPERPIXEL, 3);
            tiff.SetField(TiffTag.BITSPERSAMPLE, 8);
            tiff.SetField(TiffTag.PHOTOMETRIC, Photometric.RGB);
            tiff.SetField(TiffTag.PLANARCONFIG, PlanarConfig.CONTIG);
            tiff.SetField(TiffTag.ROWSPERSTRIP, height);
            var row = new byte[width * 3];
            for (var x = 0; x < width; x++)
            {
                row[(x * 3) + 0] = 100;
                row[(x * 3) + 1] = 149;
                row[(x * 3) + 2] = 237;
            }

            for (var y = 0; y < height; y++)
            {
                tiff.WriteScanline(row, y);
            }

            tiff.WriteDirectory();
        }

        return ms.ToArray();
    }
}
