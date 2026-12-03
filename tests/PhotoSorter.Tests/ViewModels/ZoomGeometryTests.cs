using PhotoSorter.Core.ViewModels;

namespace PhotoSorter.Tests.ViewModels;

public sealed class ZoomGeometryTests
{
    [Fact]
    public void FitScale_UsesTheTighterAxis()
    {
        // 6000x4000 into 1200x1000: width limits (0.2), not height (0.25).
        Assert.Equal(0.2, ZoomGeometry.FitScale(1200, 1000, 6000, 4000), 6);
    }

    [Fact]
    public void FitScale_WithoutImageOrViewport_IsOne()
    {
        Assert.Equal(1.0, ZoomGeometry.FitScale(1200, 1000, 0, 0));
        Assert.Equal(1.0, ZoomGeometry.FitScale(0, 0, 6000, 4000));
    }

    [Theory]
    [InlineData(0, 100, 1, 2)]
    [InlineData(30, -250, 2, 5)]
    [InlineData(-40, 80, 3, 1.5)]
    public void PanForZoomAtPoint_KeepsTheContentUnderThePointerInPlace(double pan, double pointer, double oldScale, double newScale)
    {
        // Image-local offset under the pointer before zooming...
        var local = (pointer - pan) / oldScale;

        var newPan = ZoomGeometry.PanForZoomAtPoint(pan, pointer, oldScale, newScale);

        // ...is still under the pointer afterwards.
        Assert.Equal(pointer, newPan + (newScale * local), 6);
    }

    [Fact]
    public void PanForZoomAtPoint_AtTheCenter_KeepsPanUnscaledAroundCenter()
    {
        Assert.Equal(0, ZoomGeometry.PanForZoomAtPoint(0, 0, 1, 4));
    }

    [Theory]
    [InlineData(500, 2000, 1000, 500)]   // overflow is 500 per side: allowed
    [InlineData(800, 2000, 1000, 500)]   // beyond the image edge: clamped
    [InlineData(-800, 2000, 1000, -500)]
    [InlineData(200, 800, 1000, 0)]      // image smaller than viewport: stays centered
    public void ClampPan_KeepsTheViewportCovered(double pan, double scaledExtent, double viewport, double expected)
    {
        Assert.Equal(expected, ZoomGeometry.ClampPan(pan, scaledExtent, viewport));
    }
}
