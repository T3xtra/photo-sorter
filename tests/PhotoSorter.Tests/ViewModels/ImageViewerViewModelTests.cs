using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using PhotoSorter.Core.Models;
using PhotoSorter.Core.ViewModels;
using PhotoSorter.Tests.TestDoubles;

namespace PhotoSorter.Tests.ViewModels;

public sealed class ImageViewerViewModelTests
{
    private static ImageFile MakeImage(string name) => new() { FullPath = $"/{name}", FileName = name, SizeInBytes = 1 };

    private static async Task<(ImageViewerViewModel Sut, FakeProjectService Project, FakeImageCache Cache)> CreateLoadedSutAsync(int imageCount = 3)
    {
        var project = new FakeProjectService();
        var cache = new FakeImageCache();
        var sut = new ImageViewerViewModel(project, cache, new ImmediateUiDispatcher(), new FakeSettingsService(), NullLogger<ImageViewerViewModel>.Instance);

        var images = new ImageFile[imageCount];
        for (var i = 0; i < imageCount; i++)
        {
            images[i] = MakeImage($"img{i}.jpg");
        }

        project.SetImages(images);
        project.RaiseProjectChanged();

        // The load triggered by ProjectChanged is fire-and-forget; give it a beat to complete.
        await Task.Delay(50);

        return (sut, project, cache);
    }

    [Fact]
    public async Task ProjectChanged_WithImages_LoadsFirstImage()
    {
        var (sut, _, cache) = await CreateLoadedSutAsync();

        Assert.Equal(cache.Result, sut.CurrentImageBytes);
        Assert.Contains("/img0.jpg", cache.RequestedPaths);
    }

    [Fact]
    public async Task NextImageCommand_AdvancesToSecondImage()
    {
        var (sut, _, cache) = await CreateLoadedSutAsync();

        sut.NextImageCommand.Execute(null);
        await Task.Delay(50);

        Assert.Contains("/img1.jpg", cache.RequestedPaths);
    }

    [Fact]
    public async Task CanGoToPrevious_IsFalse_OnFirstImage()
    {
        var (sut, _, _) = await CreateLoadedSutAsync();

        Assert.False(sut.CanGoToPrevious);
        Assert.True(sut.CanGoToNext);
    }

    [Fact]
    public async Task CanGoToNext_IsFalse_OnLastImage()
    {
        var (sut, project, _) = await CreateLoadedSutAsync(imageCount: 2);

        sut.NextImageCommand.Execute(null);
        await Task.Delay(50);

        Assert.False(sut.CanGoToNext);
        Assert.True(sut.CanGoToPrevious);
        Assert.Equal(1, project.CurrentIndex);
    }

    [Fact]
    public void ProjectChanged_WithNoImages_ClearsCurrentImage()
    {
        var project = new FakeProjectService();
        var cache = new FakeImageCache();
        var sut = new ImageViewerViewModel(project, cache, new ImmediateUiDispatcher(), new FakeSettingsService(), NullLogger<ImageViewerViewModel>.Instance);

        project.RaiseProjectChanged();

        Assert.Null(sut.CurrentImageBytes);
        Assert.False(sut.CanGoToNext);
        Assert.False(sut.CanGoToPrevious);
    }

    [Fact]
    public async Task ProjectChanged_WithImages_UpdatesCacheWindowAroundCurrentIndex()
    {
        var (_, _, cache) = await CreateLoadedSutAsync(imageCount: 3);

        var lastWindow = cache.WindowUpdates[^1];
        Assert.Equal(["/img0.jpg", "/img1.jpg", "/img2.jpg"], lastWindow);
    }

    [Fact]
    public async Task NextImageCommand_ShiftsCacheWindow()
    {
        var (sut, _, cache) = await CreateLoadedSutAsync(imageCount: 5);
        cache.WindowUpdates.Clear();

        sut.NextImageCommand.Execute(null);
        await Task.Delay(50);

        // Radius 5 around index 1 (img1) spans all images, listed nearest-first so the cache
        // decodes the current image before its neighbours.
        var lastWindow = cache.WindowUpdates[^1];
        Assert.Equal(["/img1.jpg", "/img2.jpg", "/img0.jpg", "/img3.jpg", "/img4.jpg"], lastWindow);
    }

    [Fact]
    public async Task ProjectChanged_WhenDecodingFails_SetsFriendlyErrorMessageInsteadOfCrashing()
    {
        var project = new FakeProjectService();
        var cache = new FakeImageCache { ExceptionToThrow = new System.IO.InvalidDataException("corrupt") };
        var sut = new ImageViewerViewModel(project, cache, new ImmediateUiDispatcher(), new FakeSettingsService(), NullLogger<ImageViewerViewModel>.Instance);

        project.SetImages([MakeImage("broken.jpg")]);
        project.RaiseProjectChanged();
        await Task.Delay(50);

        Assert.Null(sut.CurrentImageBytes);
        Assert.True(sut.HasImageLoadError);
        Assert.Contains("broken.jpg", sut.ImageLoadErrorMessage);
    }

    [Fact]
    public async Task ProjectChanged_WhenFileMissing_MentionsMissingFileInErrorMessage()
    {
        var project = new FakeProjectService();
        var cache = new FakeImageCache { ExceptionToThrow = new FileNotFoundException("not found", "/missing.jpg") };
        var sut = new ImageViewerViewModel(project, cache, new ImmediateUiDispatcher(), new FakeSettingsService(), NullLogger<ImageViewerViewModel>.Instance);

        project.SetImages([MakeImage("missing.jpg")]);
        project.RaiseProjectChanged();
        await Task.Delay(50);

        Assert.Contains("nicht gefunden", sut.ImageLoadErrorMessage);
    }

    [Fact]
    public async Task ProjectChanged_WhenAccessDenied_MentionsAccessInErrorMessage()
    {
        var project = new FakeProjectService();
        var cache = new FakeImageCache { ExceptionToThrow = new UnauthorizedAccessException("denied") };
        var sut = new ImageViewerViewModel(project, cache, new ImmediateUiDispatcher(), new FakeSettingsService(), NullLogger<ImageViewerViewModel>.Instance);

        project.SetImages([MakeImage("locked.jpg")]);
        project.RaiseProjectChanged();
        await Task.Delay(50);

        Assert.Contains("Zugriff", sut.ImageLoadErrorMessage);
    }

    [Fact]
    public async Task NextImageCommand_AfterAFailedLoad_ClearsErrorOnceANewImageLoadsSuccessfully()
    {
        var project = new FakeProjectService();
        var cache = new FakeImageCache();
        var sut = new ImageViewerViewModel(project, cache, new ImmediateUiDispatcher(), new FakeSettingsService(), NullLogger<ImageViewerViewModel>.Instance);

        project.SetImages([MakeImage("broken.jpg"), MakeImage("ok.jpg")]);
        cache.ExceptionToThrow = new System.IO.InvalidDataException("bad format");
        project.RaiseProjectChanged();
        await Task.Delay(50);
        Assert.True(sut.HasImageLoadError);

        cache.ExceptionToThrow = null;
        sut.NextImageCommand.Execute(null);
        await Task.Delay(50);

        Assert.False(sut.HasImageLoadError);
        Assert.Null(sut.ImageLoadErrorMessage);
        Assert.Equal(cache.Result, sut.CurrentImageBytes);
    }

    [Fact]
    public async Task FullQuality_IsShownOnceReady_AndIsReplacedOnNavigation()
    {
        var (sut, _, cache) = await CreateLoadedSutAsync();
        Assert.Null(sut.FullQualityImageBytes); // the preview already is full quality

        cache.FullQualityResult = [7, 7];
        sut.NextImageCommand.Execute(null);
        Assert.Equal(cache.Result, sut.CurrentImageBytes);
        Assert.Equal(cache.FullQualityResult, sut.FullQualityImageBytes);

        cache.FullQualityResult = null;
        sut.NextImageCommand.Execute(null);
        Assert.Null(sut.FullQualityImageBytes);
    }

    [Fact]
    public async Task FullQuality_WhenItFails_KeepsShowingThePreview()
    {
        var (sut, _, cache) = await CreateLoadedSutAsync();
        cache.FullQualityExceptionToThrow = new InvalidDataException();

        sut.NextImageCommand.Execute(null);

        Assert.Equal(cache.Result, sut.CurrentImageBytes);
        Assert.False(sut.HasImageLoadError);
    }

    [Fact]
    public async Task Navigation_KeepsFiveImagesInBothDirectionsCached_NearestFirst()
    {
        var (sut, project, cache) = await CreateLoadedSutAsync(20);

        project.MoveTo(10);

        Assert.Equal(
            ["/img10.jpg", "/img11.jpg", "/img9.jpg", "/img12.jpg", "/img8.jpg", "/img13.jpg", "/img7.jpg", "/img14.jpg", "/img6.jpg", "/img15.jpg", "/img5.jpg"],
            cache.WindowUpdates[^1]);
    }
}
