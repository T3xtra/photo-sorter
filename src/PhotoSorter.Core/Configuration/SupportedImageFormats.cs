using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PhotoSorter.Core.Configuration;

/// <summary>
/// Single source of truth for which file extensions PhotoSorter recognizes as images, and which
/// of those are RAW (read via LibRaw - see <c>RawPreviewImageDecoder</c>).
/// </summary>
public static class SupportedImageFormats
{
    /// <summary>Mandatory formats per the specification.</summary>
    public static readonly IReadOnlySet<string> Mandatory = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".bmp", ".tif", ".tiff",
    };

    /// <summary>Further standard formats, incl. HEIC/HEIF (.hif is what Sony and Canon cameras write), AVIF, JPEG XL and JPEG 2000.</summary>
    public static readonly IReadOnlySet<string> Optional = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".gif", ".jpe", ".jfif", ".heic", ".heif", ".hif", ".avif", ".jxl", ".jp2",
    };

    /// <summary>
    /// Camera RAW formats, one line each: Sony, Canon, Nikon, then Fujifilm, Adobe DNG, OM/Olympus,
    /// Panasonic, Pentax, Samsung, Leica, Hasselblad, Epson, Phase One and generic .raw.
    /// </summary>
    public static readonly IReadOnlySet<string> Raw = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".arw", ".araw", ".sr2", ".srf",
        ".cr2", ".cr3", ".crw",
        ".nef", ".nrw",
        ".raf", ".dng", ".orf", ".rw2", ".pef", ".srw", ".rwl", ".3fr", ".erf", ".iiq", ".raw",
    };

    public static readonly IReadOnlySet<string> All =
        new HashSet<string>(Mandatory.Concat(Optional).Concat(Raw), StringComparer.OrdinalIgnoreCase);

    public static bool IsSupported(string filePath) => All.Contains(Path.GetExtension(filePath));

    public static bool IsRaw(string filePath) => Raw.Contains(Path.GetExtension(filePath));
}
