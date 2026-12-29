using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using PhotoSorter.App.DependencyInjection;
using PhotoSorter.App.Views;
using PhotoSorter.Core.DependencyInjection;
using PhotoSorter.Core.Models;
using PhotoSorter.Core.Services.Abstractions;
using PhotoSorter.Core.ViewModels;
using PhotoSorter.Tests.Localization;
using PhotoSorter.Tests.TestDoubles;

namespace PhotoSorter.Tests.Views;

[Collection(GlobalUiStateCollection.Name)]
public sealed class MainWindowFullscreenTests
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<PhotoSorter.App.App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());

    [Fact]
    public async Task Fullscreen_HidesToolbarAndThumbnailBar_AndScrollsToCurrentImageOnReturn()
    {
        using var paths = new TempAppPathProvider();
        using var session = HeadlessUnitTestSession.StartNew(typeof(MainWindowFullscreenTests));

        await session.Dispatch(
            () =>
            {
                var project = new FakeProjectService();
                project.SetImages(Enumerable.Range(0, 100).Select(i => new ImageFile { FullPath = $"/photos/{i}.jpg", FileName = $"{i}.jpg", SizeInBytes = 1 }).ToList());

                using var services = new ServiceCollection()
                    .AddLogging()
                    .AddSingleton<IAppPathProvider>(paths)
                    .AddSingleton<IProjectService>(project)
                    .AddSingleton<IThumbnailGenerator>(new FakeThumbnailGenerator { ExceptionToThrow = new IOException() })
                    .AddPhotoSorterCore()
                    .AddPhotoSorterApp()
                    .BuildServiceProvider();
                PhotoSorter.App.App.Services = services;

                var window = new MainWindow
                {
                    DataContext = services.GetRequiredService<MainWindowViewModel>(),
                    Width = 1280,
                    Height = 800,
                };
                window.Show();
                Dispatcher.UIThread.RunJobs();

                var thumbnailBar = window.GetVisualDescendants().OfType<ThumbnailBarView>().Single();
                var toolbar = window.GetVisualDescendants().OfType<ToolbarView>().Single();
                var statusBar = window.GetVisualDescendants().OfType<StatusBarView>().Single();
                Assert.True(thumbnailBar.IsEffectivelyVisible);
                Assert.True(toolbar.IsEffectivelyVisible);

                // The focused thumbnail disappears with the bar; hotkeys must keep working regardless.
                thumbnailBar.GetVisualDescendants().OfType<Button>().First().Focus();
                PressF(window);
                Assert.Equal(WindowState.FullScreen, window.WindowState);
                Assert.False(thumbnailBar.IsEffectivelyVisible);
                Assert.False(toolbar.IsEffectivelyVisible);
                Assert.True(statusBar.IsEffectivelyVisible);

                project.MoveTo(80);
                Dispatcher.UIThread.RunJobs();
                PressF(window);
                Assert.Equal(WindowState.Normal, window.WindowState);
                Assert.True(thumbnailBar.IsEffectivelyVisible);
                Assert.True(toolbar.IsEffectivelyVisible);
                AssertCurrentThumbnailInView(thumbnailBar);

                // Same again, going backwards and sorting (which removes thumbnails) while hidden.
                PressF(window);
                project.MoveTo(30);
                for (var i = 0; i < 20; i++)
                {
                    project.RecordDecision(SortAction.Left);
                    Dispatcher.UIThread.RunJobs();
                }

                PressF(window);
                AssertCurrentThumbnailInView(thumbnailBar);

                window.Close();
            },
            CancellationToken.None);
    }

    private static void AssertCurrentThumbnailInView(ThumbnailBarView thumbnailBar)
    {
        var current = thumbnailBar.GetVisualDescendants().OfType<Button>()
            .SingleOrDefault(button => button.DataContext is ThumbnailItemViewModel { IsCurrent: true });
        Assert.NotNull(current);

        var left = current.TranslatePoint(default, thumbnailBar)!.Value.X;
        Assert.InRange(left, 0, thumbnailBar.Bounds.Width - current.Bounds.Width);
    }

    private static void PressF(Window window)
    {
        window.KeyPressQwerty(PhysicalKey.F, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.F, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
    }
}
