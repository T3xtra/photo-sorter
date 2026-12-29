using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;
using PhotoSorter.App.Views;
using PhotoSorter.App.Views.Dialogs;
using PhotoSorter.Core.Localization;
using PhotoSorter.Core.Models;
using PhotoSorter.Core.Services.Implementations;
using PhotoSorter.Core.ViewModels;
using PhotoSorter.Tests.TestDoubles;
using PhotoSorter.Tests.Views;

namespace PhotoSorter.Tests.Localization;

/// <summary>Tests that touch process-wide state (UI language, headless Avalonia) must not run alongside others.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class GlobalUiStateCollection
{
    public const string Name = "Global UI state";
}

[Collection(GlobalUiStateCollection.Name)]
public sealed class LanguageTests : IDisposable
{
    public void Dispose() => Localizer.Instance.Texts = UiTexts.German;

    [Theory]
    [InlineData(null, "de-AT", "de")]
    [InlineData(null, "en-US", "en")]
    [InlineData(null, "fr-FR", "en")]
    [InlineData("en", "de-DE", "en")]
    [InlineData("de", "en-US", "de")]
    [InlineData("xx", "de-DE", "de")]
    public void Resolve_PrefersStoredLanguage_ThenSystemLanguage(string? stored, string system, string expected) =>
        Assert.Equal(expected, Localizer.Resolve(stored, CultureInfo.GetCultureInfo(system)).LanguageCode);

    [Fact]
    public void Languages_UseTheSamePlaceholders()
    {
        foreach (var property in typeof(UiTexts).GetProperties().Where(p => p.PropertyType == typeof(string)))
        {
            var german = (string)property.GetValue(UiTexts.German)!;
            var english = (string)property.GetValue(UiTexts.English)!;

            Assert.False(string.IsNullOrWhiteSpace(english), property.Name);
            foreach (var placeholder in new[] { "{0}", "{1}" })
            {
                Assert.True(german.Contains(placeholder) == english.Contains(placeholder), property.Name);
            }
        }
    }

    [Fact]
    public void SelectingLanguage_StoresItAndUpdatesOpenSettings()
    {
        var settings = new FakeSettingsService();
        var sut = CreateSettings(settings);

        sut.SelectedLanguage = UiTexts.English;

        Assert.Equal("en", settings.Current.Language);
        Assert.Equal(1, settings.SaveCallCount);
        Assert.Equal("Not selected", sut.TargetFolders.LeftTargetDisplay);
        Assert.Equal("Next image", sut.HotkeyBindings.Single(b => b.Action == HotkeyAction.NextImage).DisplayName);

        sut.SelectedLanguage = null;
        Assert.Equal("en", settings.Current.Language);
    }

    [Fact]
    public void ChangingLanguage_TranslatesVisibleImageError()
    {
        var project = new FakeProjectService();
        project.SetImages([new ImageFile { FullPath = "/a.jpg", FileName = "a.jpg", SizeInBytes = 1 }]);
        var cache = new FakeImageCache { ExceptionToThrow = new FileNotFoundException() };
        var sut = new ImageViewerViewModel(
            project, cache, new ImmediateUiDispatcher(), new FakeSettingsService(), NullLogger<ImageViewerViewModel>.Instance);

        Localizer.Instance.Texts = UiTexts.English;

        Assert.Equal("File not found: a.jpg", sut.ImageLoadErrorMessage);
    }

    [Fact]
    public async Task SwitchingLanguage_UpdatesOpenWindowsWithoutRestart()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(MainWindowFullscreenTests));
        await session.Dispatch(
            () =>
            {
                var settings = new FakeSettingsService();
                var viewModel = CreateSettings(settings);
                var statusBar = new Window
                {
                    Content = new StatusBarView
                    {
                        DataContext = new StatusBarViewModel(new FakeProjectService(), new ImmediateUiDispatcher()) { LeftCount = 7 },
                    },
                };
                var window = new SettingsWindow(viewModel);
                statusBar.Show();
                window.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Einstellungen", window.Title);
                Assert.Contains("Links: 7", ShownTexts(statusBar));

                window.GetVisualDescendants().OfType<ComboBox>().Single().SelectedItem = UiTexts.English;
                Dispatcher.UIThread.RunJobs();

                Assert.Equal("Settings", window.Title);
                Assert.Contains("Remember folders", ShownTexts(window));
                Assert.Contains("Left: 7", ShownTexts(statusBar));
                Assert.Contains("No image loaded", ShownTexts(statusBar));

                window.Close();
                statusBar.Close();
                Assert.Equal("en", settings.Current.Language);
            },
            CancellationToken.None);
    }

    private static string[] ShownTexts(Window window) =>
        window.GetVisualDescendants().OfType<TextBlock>()
            .Select(t => t.Inlines is { Count: > 0 } inlines ? inlines.Text ?? string.Empty : t.Text ?? string.Empty)
            .ToArray();

    private static SettingsViewModel CreateSettings(FakeSettingsService settings) =>
        new(settings, new HotkeyService(settings), new TargetFoldersViewModel(new FakeFolderPickerService(), new FakeProjectService(), settings));
}
