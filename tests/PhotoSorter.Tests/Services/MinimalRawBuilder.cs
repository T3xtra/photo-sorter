using System;
using System.IO;
using System.Linq;
using SkiaSharp;

namespace PhotoSorter.Tests.Services;

/// <summary>
/// Builds a small but valid DNG (the one openly documented RAW format; proprietary ones like ARW can
/// only be written by cameras): uncompressed Bayer sensor data plus an embedded preview JPEG - the
/// same structure as a camera RAW file, so RAW reading is tested without shipping a real one.
/// </summary>
internal static class MinimalRawBuilder
{
    private const ushort Byte = 1;
    private const ushort Ascii = 2;
    private const ushort Short = 3;
    private const ushort Long = 4;
    private const ushort SRational = 10;

    public static byte[] CreateJpeg(int width, int height) => TestImages.Encode(width, height, SKEncodedImageFormat.Jpeg);

    public static byte[] Build(int sensorWidth, int sensorHeight, byte[] previewJpeg, int previewWidth, int previewHeight, int orientation = 1)
    {
        var sensor = new byte[sensorWidth * sensorHeight * 2];
        for (var i = 0; i < sensorWidth * sensorHeight; i++)
        {
            BitConverter.TryWriteBytes(sensor.AsSpan(i * 2), (ushort)(8000 + (i % 97 * 200)));
        }

        // Two passes: the first one only measures the directories so the data offsets are known.
        var directorySize = Directories(0, 0).Length;
        var directories = Directories(directorySize, directorySize + previewJpeg.Length);
        return [.. directories, .. previewJpeg, .. sensor];

        byte[] Directories(int previewOffset, int sensorOffset)
        {
            // Identity color matrix, as signed rationals.
            var matrix = Enumerable.Range(0, 9).SelectMany(i => Ints(i % 4 == 0 ? 1 : 0, 1)).ToArray();
            Tag[] Ifd0(int subIfdOffset) =>
            [
                new(254, Long, 1, Ints(1)), // reduced-resolution image
                new(256, Long, 1, Ints(previewWidth)),
                new(257, Long, 1, Ints(previewHeight)),
                new(258, Short, 3, Shorts(8, 8, 8)),
                new(259, Short, 1, Shorts(7)), // JPEG
                new(262, Short, 1, Shorts(6)), // YCbCr
                new(271, Ascii, 5, "Test\0"u8.ToArray()),
                new(272, Ascii, 5, "Test\0"u8.ToArray()),
                new(273, Long, 1, Ints(previewOffset)),
                new(274, Short, 1, Shorts(orientation)),
                new(277, Short, 1, Shorts(3)),
                new(278, Long, 1, Ints(previewHeight)),
                new(279, Long, 1, Ints(previewJpeg.Length)),
                new(330, Long, 1, Ints(subIfdOffset)),
                new(50706, Byte, 4, [1, 4, 0, 0]), // DNGVersion
                new(50708, Ascii, 5, "Test\0"u8.ToArray()),
                new(50721, SRational, 9, matrix),
            ];

            var subIfdOffset = 8 + WriteIfd(Ifd0(0), 8).Length;
            Tag[] sensorIfd =
            [
                new(254, Long, 1, Ints(0)),
                new(256, Long, 1, Ints(sensorWidth)),
                new(257, Long, 1, Ints(sensorHeight)),
                new(258, Short, 1, Shorts(16)),
                new(259, Short, 1, Shorts(1)), // uncompressed
                new(262, Short, 1, Shorts(32803)), // color filter array
                new(273, Long, 1, Ints(sensorOffset)),
                new(277, Short, 1, Shorts(1)),
                new(278, Long, 1, Ints(sensorHeight)),
                new(279, Long, 1, Ints(sensor.Length)),
                new(33421, Short, 2, Shorts(2, 2)),
                new(33422, Byte, 4, [0, 1, 1, 2]), // RGGB
            ];
            return [(byte)'I', (byte)'I', 42, 0, 8, 0, 0, 0, .. WriteIfd(Ifd0(subIfdOffset), 8), .. WriteIfd(sensorIfd, subIfdOffset)];
        }
    }

    /// <summary>Writes a directory located at <paramref name="offset"/>, followed by its values longer than 4 bytes.</summary>
    private static byte[] WriteIfd(Tag[] tags, int offset)
    {
        using var entries = new MemoryStream();
        using var values = new MemoryStream();
        using var writer = new BinaryWriter(entries); // always little-endian, matching "II"
        var valuesOffset = offset + 2 + (tags.Length * 12) + 4;

        writer.Write((ushort)tags.Length);
        foreach (var tag in tags)
        {
            writer.Write(tag.Id);
            writer.Write(tag.Type);
            writer.Write(tag.Count);
            if (tag.Value.Length <= 4)
            {
                writer.Write(tag.Value);
                writer.Write(new byte[4 - tag.Value.Length]);
            }
            else
            {
                writer.Write(valuesOffset + (int)values.Length);
                values.Write(tag.Value);
                values.Write(new byte[tag.Value.Length % 2]);
            }
        }

        writer.Write(0); // no next directory
        writer.Flush();
        return [.. entries.ToArray(), .. values.ToArray()];
    }

    private static byte[] Ints(params int[] values) => values.SelectMany(BitConverter.GetBytes).ToArray();

    private static byte[] Shorts(params int[] values) => values.SelectMany(v => BitConverter.GetBytes((ushort)v)).ToArray();

    private sealed record Tag(ushort Id, ushort Type, int Count, byte[] Value);
}
