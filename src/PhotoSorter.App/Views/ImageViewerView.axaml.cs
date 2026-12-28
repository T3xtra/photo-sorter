using System;
using System.Linq;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using PhotoSorter.Core.Services.Implementations;
using PhotoSorter.Core.ViewModels;
using SkiaSharp;

namespace PhotoSorter.App.Views;

public partial class ImageViewerView : UserControl
{
    /// <summary>Used when the screen can't be determined (e.g. before the window is shown): 4K width.</summary>
    private const int FallbackDisplayPixelWidth = 3840;

    private Point? _panStartPointerPosition;
    private double _panStartOffsetX;
    private double _panStartOffsetY;

    /// <summary>The zoom part of the image's RenderTransform (transforms get no generated name fields).</summary>
    private readonly ScaleTransform _zoomScale;

    private ImageViewerViewModel? _subscribedViewModel;
    private Bitmap? _bitmap;
    private bool _bitmapIsFullResolution;

    /// <summary>Native pixel size of the current image, independent of the (possibly downscaled) displayed bitmap.</summary>
    private PixelSize _imagePixelSize;

    /// <summary>Incremented per decode request so a slower, superseded decode never replaces a newer one.</summary>
    private int _decodeVersion;

    private Task _previewLoad = Task.CompletedTask;

    public ImageViewerView()
    {
        InitializeComponent();
        _zoomScale = ((TransformGroup)DisplayedImage.RenderTransform!).Children.OfType<ScaleTransform>().Single();
        DataContextChanged += OnDataContextChanged;
        SizeChanged += (_, _) => ApplyZoom();
        PointerWheelChanged += OnPointerWheelChanged;
        PointerPressed += OnPointerPressed;
        PointerMoved += OnPointerMoved;
        PointerReleased += OnPointerReleased;
        DoubleTapped += OnDoubleTapped;
    }

    private ImageViewerViewModel? ViewModel => DataContext as ImageViewerViewModel;

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribedViewModel is not null)
        {
            _subscribedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _subscribedViewModel = ViewModel;

        if (_subscribedViewModel is not null)
        {
            _subscribedViewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        ShowCurrentImage();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ImageViewerViewModel.CurrentImageBytes):
                ShowCurrentImage();
                break;
            case nameof(ImageViewerViewModel.FullQualityImageBytes):
                _ = ShowFullQualityAsync();
                break;
            case nameof(ImageViewerViewModel.ZoomFactor):
                ApplyZoom();
                break;
            case nameof(ImageViewerViewModel.ZoomMode):
                ApplyZoom();
                if (ViewModel is { ZoomMode: ZoomMode.Manual } manual
                    && (manual.FullQualityImageBytes ?? manual.CurrentImageBytes) is { } bytes
                    && !_bitmapIsFullResolution)
                {
                    // Zooming in needs native pixels; the screen-sized bitmap is swapped for a full one.
                    _ = LoadBitmapAsync(bytes, fullResolution: true);
                }

                break;
        }
    }

    /// <summary>
    /// Clears the previous image right away (so it doesn't flash back after the sort swipe) and
    /// decodes the new one on the thread pool - never on the UI thread.
    /// </summary>
    private void ShowCurrentImage()
    {
        ReplaceBitmap(null);
        _imagePixelSize = default;
        ApplyZoom();

        if (ViewModel?.CurrentImageBytes is { } bytes)
        {
            _previewLoad = LoadBitmapAsync(bytes, fullResolution: ViewModel.ZoomMode == ZoomMode.Manual);
        }
        else
        {
            _decodeVersion++;
        }
    }

    /// <summary>
    /// Replaces the preview by the sharp version. Lets the preview, which decodes much faster, appear
    /// first - otherwise an already preloaded sharp version would leave the canvas empty for longer.
    /// </summary>
    private async Task ShowFullQualityAsync()
    {
        if (ViewModel?.FullQualityImageBytes is not { } bytes)
        {
            return;
        }

        await _previewLoad;
        if (ViewModel is { } viewModel && ReferenceEquals(viewModel.FullQualityImageBytes, bytes))
        {
            await LoadBitmapAsync(bytes, fullResolution: viewModel.ZoomMode == ZoomMode.Manual);
        }
    }

    private async Task LoadBitmapAsync(byte[] bytes, bool fullResolution)
    {
        var version = ++_decodeVersion;
        var maxWidth = fullResolution ? int.MaxValue : DisplayPixelWidth();

        Bitmap bitmap;
        PixelSize imagePixelSize;
        try
        {
            (bitmap, imagePixelSize) = await Task.Run(() => Decode(bytes, maxWidth));
        }
        catch (Exception)
        {
            // Core already validated the header (IImageDecoder) and reports unreadable files;
            // content Skia still can't decode just leaves the canvas empty.
            return;
        }

        if (version != _decodeVersion)
        {
            bitmap.Dispose();
            return;
        }

        var previousPixelWidth = _imagePixelSize.Width;
        _imagePixelSize = imagePixelSize;
        _bitmapIsFullResolution = bitmap.PixelSize.Width >= imagePixelSize.Width;
        ReplaceBitmap(bitmap);

        // The full-quality version has more native pixels than the preview it replaces; keep the size on screen.
        if (previousPixelWidth > 0 && ViewModel is { ZoomMode: ZoomMode.Manual } viewModel)
        {
            viewModel.ZoomFactor *= (double)previousPixelWidth / imagePixelSize.Width;
        }

        ApplyZoom();
    }

    /// <summary>
    /// Decodes at most <paramref name="maxWidth"/> pixels wide: Skia's JPEG decoder scales during
    /// decode, so this is far cheaper (time and memory) than decoding full size and scaling down.
    /// </summary>
    private static (Bitmap Bitmap, PixelSize ImagePixelSize) Decode(byte[] bytes, int maxWidth)
    {
        using var codec = SKCodec.Create(new MemoryStream(bytes))
            ?? throw new InvalidDataException("Unsupported image data.");
        var imagePixelSize = ImageCodec.SwapsDimensions(codec.EncodedOrigin)
            ? new PixelSize(codec.Info.Height, codec.Info.Width)
            : new PixelSize(codec.Info.Width, codec.Info.Height);

        // Avalonia ignores the orientation, so e.g. portrait photos would lie on their side.
        if (codec.EncodedOrigin != SKEncodedOrigin.TopLeft)
        {
            using var upright = ImageCodec.Decode(bytes, maxWidth == int.MaxValue ? null : maxWidth);
            var format = upright.ColorType == SKColorType.Rgba8888 ? PixelFormats.Rgba8888 : PixelFormats.Bgra8888;
            var uprightBitmap = new Bitmap(
                format, AlphaFormat.Premul, upright.GetPixels(), new PixelSize(upright.Width, upright.Height), new Vector(96, 96), upright.RowBytes);
            return (uprightBitmap, imagePixelSize);
        }

        using var stream = new MemoryStream(bytes);
        var bitmap = imagePixelSize.Width > maxWidth
            ? Bitmap.DecodeToWidth(stream, maxWidth, BitmapInterpolationMode.HighQuality)
            : new Bitmap(stream);

        return (bitmap, imagePixelSize);
    }

    /// <summary>Physical pixel width of the screen showing this view - the most a fit-to-window image can use.</summary>
    private int DisplayPixelWidth() =>
        TopLevel.GetTopLevel(this)?.Screens?.ScreenFromVisual(this)?.Bounds.Width ?? FallbackDisplayPixelWidth;

    private void ReplaceBitmap(Bitmap? bitmap)
    {
        DisplayedImage.Source = bitmap;
        _bitmap?.Dispose();
        _bitmap = bitmap;
        if (bitmap is null)
        {
            _bitmapIsFullResolution = false;
        }
    }

    /// <summary>
    /// Native image size in layout units (DIPs): on a Retina display (render scaling 2) one image
    /// pixel per physical pixel - i.e. true "100 %" - is half a DIP.
    /// </summary>
    private Size NativeImageSize()
    {
        var renderScaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;
        return new Size(_imagePixelSize.Width / renderScaling, _imagePixelSize.Height / renderScaling);
    }

    private double FitScale()
    {
        var native = NativeImageSize();
        return ZoomGeometry.FitScale(Bounds.Width, Bounds.Height, native.Width, native.Height);
    }

    /// <summary>
    /// Render scale on top of the fit-to-window layout: 1 while fitting, ZoomFactor / fit scale in
    /// manual zoom (so ZoomFactor 1.0 is still native pixel size, see architecture decision #13).
    /// </summary>
    private double RenderScale() =>
        ViewModel is { ZoomMode: ZoomMode.Manual } viewModel && _imagePixelSize.Width > 0
            ? viewModel.ZoomFactor / FitScale()
            : 1.0;

    /// <summary>
    /// The image is always laid out fit-to-window (Stretch="Uniform"); manual zoom is purely a
    /// render transform, so layout never clips it and Skia still samples the full-resolution bitmap.
    /// </summary>
    private void ApplyZoom()
    {
        var scale = RenderScale();
        _zoomScale.ScaleX = scale;
        _zoomScale.ScaleY = scale;

        if (ViewModel is { } viewModel)
        {
            if (_imagePixelSize.Width > 0)
            {
                viewModel.FitScale = FitScale();
            }

            // Zooming out (or resizing) may leave the old pan pointing past the image edge.
            SetPanClamped(viewModel.PanOffsetX, viewModel.PanOffsetY);
        }
    }

    private void SetPanClamped(double offsetX, double offsetY)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        // Displayed size = native size (DIPs) x fit scale x render scale.
        var native = NativeImageSize();
        var displayScale = FitScale() * RenderScale();
        viewModel.SetPan(
            ZoomGeometry.ClampPan(offsetX, native.Width * displayScale, Bounds.Width),
            ZoomGeometry.ClampPan(offsetY, native.Height * displayScale, Bounds.Height));
    }

    /// <summary>Zooms toward the mouse pointer: the image content under it stays in place.</summary>
    private void OnPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        var viewModel = ViewModel;
        if (viewModel is null)
        {
            return;
        }

        var oldScale = RenderScale();
        var oldPanX = viewModel.PanOffsetX;
        var oldPanY = viewModel.PanOffsetY;

        // While fitting, the visible size is the fit scale; passing it lets the transition into
        // manual zoom continue smoothly from there instead of jumping to ~100 % (decision #35).
        double? currentDisplayScale = viewModel.ZoomMode == ZoomMode.FitToWindow && _imagePixelSize.Width > 0
            ? FitScale()
            : null;
        viewModel.ApplyZoomDelta(e.Delta.Y, currentDisplayScale);

        var newScale = RenderScale();
        var pointer = e.GetPosition(this);
        SetPanClamped(
            ZoomGeometry.PanForZoomAtPoint(oldPanX, pointer.X - (Bounds.Width / 2), oldScale, newScale),
            ZoomGeometry.PanForZoomAtPoint(oldPanY, pointer.Y - (Bounds.Height / 2), oldScale, newScale));
        e.Handled = true;
    }

    /// <summary>
    /// The middle mouse button always pans (docs/architecture-decisions.md, Punkt 1). While zoomed
    /// in, the left button pans too - trackpads and the Magic Mouse have no middle button, and
    /// drag-to-sort (the reason the left button is kept free) only applies to the fitted image.
    /// </summary>
    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var properties = e.GetCurrentPoint(this).Properties;
        var leftPanAllowed = properties.IsLeftButtonPressed && ViewModel?.ZoomMode == ZoomMode.Manual;
        if (!properties.IsMiddleButtonPressed && !leftPanAllowed)
        {
            return;
        }

        _panStartPointerPosition = e.GetPosition(this);
        _panStartOffsetX = ViewModel?.PanOffsetX ?? 0;
        _panStartOffsetY = ViewModel?.PanOffsetY ?? 0;
        e.Pointer.Capture(this);
        Cursor = new Cursor(StandardCursorType.SizeAll);

        // Left presses stay unhandled so a double-click still toggles the zoom mode.
        e.Handled = properties.IsMiddleButtonPressed;
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_panStartPointerPosition is not { } start)
        {
            return;
        }

        var current = e.GetPosition(this);
        SetPanClamped(_panStartOffsetX + (current.X - start.X), _panStartOffsetY + (current.Y - start.Y));
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_panStartPointerPosition is null)
        {
            return;
        }

        _panStartPointerPosition = null;
        Cursor = null;
        e.Pointer.Capture(null);
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e) =>
        ViewModel?.ToggleZoomModeCommand.Execute(null);
}
