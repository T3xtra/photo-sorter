using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using PhotoSorter.Core.Models;
using PhotoSorter.Core.Models.Persistence;
using PhotoSorter.Core.Services.Implementations;

namespace PhotoSorter.Tests.Services;

public sealed class JsonProjectFileSerializerTests : IDisposable
{
    private readonly string _root;

    public JsonProjectFileSerializerTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "PhotoSorterTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task SaveAsync_ThenLoadAsync_RoundTripsAllFields()
    {
        var sut = new JsonProjectFileSerializer(NullLogger<JsonProjectFileSerializer>.Instance);
        var path = Path.Combine(_root, "session.photosort");
        var data = new ProjectFileDto
        {
            SourceFolders = ["/photos/a", "/photos/b"],
            ImagePaths = ["/photos/a/1.jpg", "/photos/a/2.jpg"],
            LeftTarget = new TargetFolderDto { IsTrash = true },
            RightTarget = new TargetFolderDto { IsTrash = false, Path = "/export" },
            UpTarget = new TargetFolderDto { IsTrash = false, Path = "/up" },
            DownTarget = new TargetFolderDto { IsTrash = false, Path = "/down" },
            Decisions =
            [
                new DecisionDto { ImagePath = "/photos/a/1.jpg", Action = SortAction.Left },
                new DecisionDto { ImagePath = "/photos/a/2.jpg", Action = SortAction.Up },
            ],
            CurrentIndex = 1,
        };

        await sut.SaveAsync(data, path);
        var loaded = await sut.LoadAsync(path);

        Assert.NotNull(loaded);
        Assert.Equal(data.SourceFolders, loaded!.SourceFolders);
        Assert.Equal(data.ImagePaths, loaded.ImagePaths);
        Assert.True(loaded.LeftTarget!.IsTrash);
        Assert.Equal("/export", loaded.RightTarget!.Path);
        Assert.Equal("/up", loaded.UpTarget!.Path);
        Assert.Equal("/down", loaded.DownTarget!.Path);
        Assert.Equal(2, loaded.Decisions.Count);
        Assert.Equal(SortAction.Left, loaded.Decisions[0].Action);
        Assert.Equal(SortAction.Up, loaded.Decisions[1].Action);
        Assert.Equal(1, loaded.CurrentIndex);
    }

    /// <summary>
    /// Regression test for the enum-ordinal-stability requirement documented on
    /// <see cref="SortAction"/>: <see cref="DecisionDto.Action"/> is serialized by its numeric
    /// value (no <c>JsonStringEnumConverter</c> configured), so a project file saved by an older
    /// version of the app (before <c>Up</c>/<c>Down</c> existed) must still deserialize its
    /// "Right" (ordinal 1) decisions as <see cref="SortAction.Right"/>, not something else.
    /// </summary>
    [Fact]
    public async Task LoadAsync_OldFileWithIntegerActionOne_StillResolvesToRight()
    {
        var sut = new JsonProjectFileSerializer(NullLogger<JsonProjectFileSerializer>.Instance);
        var path = Path.Combine(_root, "legacy.photosort");
        await File.WriteAllTextAsync(path, """
            {
                "SourceFolders": ["/photos"],
                "ImagePaths": ["/photos/1.jpg"],
                "Decisions": [{ "ImagePath": "/photos/1.jpg", "Action": 1 }],
                "CurrentIndex": -1
            }
            """);

        var loaded = await sut.LoadAsync(path);

        Assert.NotNull(loaded);
        Assert.Equal(SortAction.Right, loaded!.Decisions[0].Action);
    }

    [Fact]
    public async Task LoadAsync_WhenFileDoesNotExist_ReturnsNull()
    {
        var sut = new JsonProjectFileSerializer(NullLogger<JsonProjectFileSerializer>.Instance);

        var loaded = await sut.LoadAsync(Path.Combine(_root, "missing.photosort"));

        Assert.Null(loaded);
    }

    [Fact]
    public async Task LoadAsync_WhenFileIsCorrupt_ReturnsNullWithoutThrowing()
    {
        var sut = new JsonProjectFileSerializer(NullLogger<JsonProjectFileSerializer>.Instance);
        var path = Path.Combine(_root, "corrupt.photosort");
        await File.WriteAllTextAsync(path, "{ not valid json");

        var loaded = await sut.LoadAsync(path);

        Assert.Null(loaded);
    }

    /// <summary>
    /// Regression test (Roadmap Phase 16: Zugriffsfehler / Projektwiederherstellung): the previous
    /// implementation called File.OpenRead outside its try block, so a permission-denied project
    /// file (e.g. the autosave file restored at startup) would throw an unhandled
    /// UnauthorizedAccessException instead of the graceful "restore failed" path.
    /// </summary>
    [Fact]
    public async Task LoadAsync_WhenFileIsUnreadable_ReturnsNullWithoutThrowing()
    {
        if (OperatingSystem.IsWindows())
        {
            return; // POSIX permission bits aren't a reliable way to force access-denied on Windows.
        }

        var sut = new JsonProjectFileSerializer(NullLogger<JsonProjectFileSerializer>.Instance);
        var path = Path.Combine(_root, "unreadable.photosort");
        await File.WriteAllTextAsync(path, "{}");
        File.SetUnixFileMode(path, UnixFileMode.None);

        var loaded = await sut.LoadAsync(path);

        Assert.Null(loaded);
    }

    [Fact]
    public async Task SaveAsync_CreatesMissingDirectory()
    {
        var sut = new JsonProjectFileSerializer(NullLogger<JsonProjectFileSerializer>.Instance);
        var nestedPath = Path.Combine(_root, "nested", "session.photosort");

        await sut.SaveAsync(new ProjectFileDto(), nestedPath);

        Assert.True(File.Exists(nestedPath));
    }

    [Fact]
    public async Task SaveAsync_ManyOverlappingSaves_AllSucceed_AndLastOneWins()
    {
        var sut = new JsonProjectFileSerializer(NullLogger<JsonProjectFileSerializer>.Instance);
        var path = Path.Combine(_root, "session.photosort");

        // Auto-save fires un-awaited on every sort decision, so saves overlap in practice.
        var saves = Enumerable.Range(0, 20)
            .Select(i => sut.SaveAsync(new ProjectFileDto { CurrentIndex = i }, path))
            .ToArray();
        await Task.WhenAll(saves);

        var loaded = await sut.LoadAsync(path);
        Assert.Equal(19, loaded!.CurrentIndex);
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public async Task SaveAsync_WhenWriteFails_KeepsThePreviousFileIntact()
    {
        var sut = new JsonProjectFileSerializer(NullLogger<JsonProjectFileSerializer>.Instance);
        var path = Path.Combine(_root, "session.photosort");
        await sut.SaveAsync(new ProjectFileDto { CurrentIndex = 7 }, path);

        // A cancelled save stands in for a crash mid-write: the target must not be truncated.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => sut.SaveAsync(new ProjectFileDto { CurrentIndex = 8 }, path, new CancellationToken(canceled: true)));

        var loaded = await sut.LoadAsync(path);
        Assert.Equal(7, loaded!.CurrentIndex);
    }
}
