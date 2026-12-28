using ImageMagick;
using PhotoSorter.Core.Services.Implementations;
using SkiaSharp;

namespace PhotoSorter.Tests.Services;

public sealed class ImageOrientationTests
{
    public static TheoryData<int, MagickFormat> Cases()
    {
        var data = new TheoryData<int, MagickFormat>();
        for (var orientation = 1; orientation <= 8; orientation++)
        {
            data.Add(orientation, MagickFormat.Jpeg);
            data.Add(orientation, MagickFormat.Tiff);
        }

        return data;
    }

    /// <summary>Four differently colored quadrants tell all eight orientations apart; Magick's own AutoOrient is the reference.</summary>
    [Theory]
    [MemberData(nameof(Cases))]
    public void Decode_AppliesTheStoredOrientation(int orientation, MagickFormat format)
    {
        using var image = new MagickImage(MagickColors.Red, 120, 80);
        image.Composite(new MagickImage(MagickColors.Lime, 60, 40), 60, 0);
        image.Composite(new MagickImage(MagickColors.Blue, 60, 40), 0, 40);
        image.Composite(new MagickImage(MagickColors.White, 60, 40), 60, 40);
        var exif = new ExifProfile();
        exif.SetValue(ExifTag.Orientation, (ushort)orientation);
        image.SetProfile(exif);
        image.Orientation = (Orientation)orientation;
        var encoded = image.ToByteArray(format);
        image.AutoOrient();

        using var actual = ImageCodec.Decode(encoded, maxSize: null);

        Assert.Equal((image.Width, image.Height), ((uint)actual.Width, (uint)actual.Height));
        using var pixels = image.GetPixels();
        foreach (var (x, y) in new[] { (20, 20), (actual.Width - 20, 20), (20, actual.Height - 20), (actual.Width - 20, actual.Height - 20) })
        {
            var expected = pixels.GetPixel(x, y).ToColor()!;
            var color = actual.GetPixel(x, y);
            Assert.Equal((expected.R > 127, expected.G > 127, expected.B > 127), (color.Red > 127, color.Green > 127, color.Blue > 127));
        }

        var thumbnail = TestImages.Inspect(ImageCodec.CreateThumbnailPng(encoded, 60));
        Assert.Equal(image.Width > image.Height, thumbnail.Width > thumbnail.Height);
    }
}
