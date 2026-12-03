using System;

namespace PhotoSorter.Core.ViewModels;

/// <summary>
/// Pure zoom/pan math for the image viewer. The image is always laid out "fit to window" and
/// centered; manual zoom is a render scale around its center followed by the pan offset, so a
/// point at offset <c>u</c> from the image center lands on screen at <c>center + pan + scale * u</c>.
/// </summary>
public static class ZoomGeometry
{
    /// <summary>Native-pixel fraction at which the image fits the viewport (what <c>Stretch.Uniform</c> shows).</summary>
    public static double FitScale(double viewportWidth, double viewportHeight, double imageWidth, double imageHeight) =>
        imageWidth <= 0 || imageHeight <= 0 || viewportWidth <= 0 || viewportHeight <= 0
            ? 1.0
            : Math.Min(viewportWidth / imageWidth, viewportHeight / imageHeight);

    /// <summary>
    /// Pan offset that keeps the content under <paramref name="pointerFromCenter"/> (pointer
    /// position relative to the viewport center) in place when the render scale changes.
    /// </summary>
    public static double PanForZoomAtPoint(double pan, double pointerFromCenter, double oldScale, double newScale) =>
        pointerFromCenter - ((newScale / oldScale) * (pointerFromCenter - pan));

    /// <summary>
    /// Limits the pan so the zoomed image always covers the viewport along this axis (no empty
    /// space beside it), or stays centered while it's smaller than the viewport.
    /// </summary>
    public static double ClampPan(double pan, double scaledImageExtent, double viewportExtent)
    {
        var maxOffset = Math.Max(0, (scaledImageExtent - viewportExtent) / 2);
        return Math.Clamp(pan, -maxOffset, maxOffset);
    }
}
