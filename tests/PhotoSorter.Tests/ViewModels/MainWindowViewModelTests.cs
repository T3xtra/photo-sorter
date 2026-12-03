using Microsoft.Extensions.Logging.Abstractions;
using PhotoSorter.Core.Services.Implementations;
using PhotoSorter.Core.ViewModels;
using PhotoSorter.Tests.TestDoubles;

namespace PhotoSorter.Tests.ViewModels;

public sealed class MainWindowViewModelTests
{
    private static MainWindowViewModel CreateSut()
    {
        var projectService = new FakeProjectService();
        var uiDispatcher = new ImmediateUiDispatcher();

        var toolbar = new ToolbarViewModel(
            new FakeFolderPickerService(),
            projectService,
            new FakeFileMoveService(),
            new FakeApplyConfirmationDialogService(),
            new FakeMessageDialogService(),
            new FakeSettingsDialogService(),
            new FakeSettingsService(),
            new HotkeyService(new FakeSettingsService()),
            NullLogger<ToolbarViewModel>.Instance);
        var thumbnailBar = new ThumbnailBarViewModel(projectService, new FakeThumbnailGenerator(), uiDispatcher, NullLogger<ThumbnailBarViewModel>.Instance);
        var imageViewer = new ImageViewerViewModel(projectService, new FakeImageCache(), uiDispatcher, new FakeSettingsService(), NullLogger<ImageViewerViewModel>.Instance);
        var statusBar = new StatusBarViewModel(projectService, uiDispatcher);

        return new MainWindowViewModel(toolbar, thumbnailBar, imageViewer, statusBar);
    }

    [Fact]
    public void Constructor_InitializesZoomDisplayTo100Percent()
    {
        var sut = CreateSut();

        Assert.Equal(100, sut.StatusBarViewModel.ZoomPercentage);
    }

    [Fact]
    public void WhileFittingToWindow_StatusBarShowsTheFitScale_NotOneHundredPercent()
    {
        var sut = CreateSut();

        sut.ImageViewerViewModel.FitScale = 0.2; // a 6000 px wide photo fitted into a 1200 px wide window

        Assert.Equal(20, sut.StatusBarViewModel.ZoomPercentage);
    }

    [Fact]
    public void FirstWheelZoomFromFit_ContinuesFromTheFitScale()
    {
        var sut = CreateSut();
        sut.ImageViewerViewModel.FitScale = 0.2;

        sut.ImageViewerViewModel.ApplyZoomDelta(1, currentDisplayScale: 0.2);

        Assert.Equal(22, sut.StatusBarViewModel.ZoomPercentage);
    }

    [Fact]
    public void ImageViewerZoomFactorChange_UpdatesStatusBarZoomPercentage()
    {
        var sut = CreateSut();

        sut.ImageViewerViewModel.ApplyZoomDelta(1);

        Assert.Equal((int)System.Math.Round(sut.ImageViewerViewModel.ZoomFactor * 100), sut.StatusBarViewModel.ZoomPercentage);
        Assert.True(sut.StatusBarViewModel.ZoomPercentage > 100);
    }

    [Fact]
    public void Constructor_WiresStatusBarResetZoomCommand_ToImageViewerResetZoomCommand()
    {
        var sut = CreateSut();

        Assert.Same(sut.ImageViewerViewModel.ResetZoomCommand, sut.StatusBarViewModel.ResetZoomCommand);
    }

    [Fact]
    public void StatusBarResetZoomCommand_WhenExecuted_ResetsImageViewerZoom()
    {
        var sut = CreateSut();
        sut.ImageViewerViewModel.ApplyZoomDelta(1);

        sut.StatusBarViewModel.ResetZoomCommand!.Execute(null);

        Assert.Equal(ZoomMode.FitToWindow, sut.ImageViewerViewModel.ZoomMode);
        Assert.Equal(1.0, sut.ImageViewerViewModel.ZoomFactor);
    }
}
