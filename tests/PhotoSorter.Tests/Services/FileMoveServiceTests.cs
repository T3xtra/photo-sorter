using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using PhotoSorter.Core.Models;
using PhotoSorter.Core.Services.Implementations;
using PhotoSorter.Tests.TestDoubles;

namespace PhotoSorter.Tests.Services;

public sealed class FileMoveServiceTests : IDisposable
{
    private readonly string _root;

    private static Dictionary<SortAction, TargetFolder?> Targets(
        TargetFolder? left = null, TargetFolder? right = null, TargetFolder? up = null, TargetFolder? down = null) => new()
    {
        [SortAction.Left] = left,
        [SortAction.Right] = right,
        [SortAction.Up] = up,
        [SortAction.Down] = down,
    };

    public FileMoveServiceTests()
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

    private ImageFile CreateSourceFile(string name)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllBytes(path, [1, 2, 3]);
        return new ImageFile { FullPath = path, FileName = name, SizeInBytes = 3 };
    }

    [Fact]
    public async Task ApplyAsync_MovesFileToRealFolderTarget()
    {
        var image = CreateSourceFile("a.jpg");
        var targetDir = Path.Combine(_root, "target");
        var sut = new FileMoveService(new FakeTrashService(), NullLogger<FileMoveService>.Instance);

        var result = await sut.ApplyAsync([new SortDecision(image, SortAction.Right)], Targets(right: TargetFolder.At(targetDir)));

        Assert.Single(result.SucceededImages);
        Assert.Empty(result.Errors);
        Assert.True(File.Exists(Path.Combine(targetDir, "a.jpg")));
        Assert.False(File.Exists(image.FullPath));
    }

    [Fact]
    public async Task ApplyAsync_ForLeftTrashTarget_CallsTrashService()
    {
        var image = CreateSourceFile("a.jpg");
        var trash = new FakeTrashService();
        var sut = new FileMoveService(trash, NullLogger<FileMoveService>.Instance);

        var result = await sut.ApplyAsync([new SortDecision(image, SortAction.Left)], Targets(left: TargetFolder.Trash()));

        Assert.Single(result.SucceededImages);
        Assert.Contains(image.FullPath, trash.TrashedPaths);
    }

    [Fact]
    public async Task ApplyAsync_WhenTrashDialogIsCancelled_RecordsError_AndStillReportsOtherMovedFiles()
    {
        var trashed = CreateSourceFile("a.jpg");
        var moved = CreateSourceFile("b.jpg");
        var targetDir = Path.Combine(_root, "target");
        // The Windows Recycle Bin dialog's "Cancel" surfaces as OperationCanceledException.
        var trash = new FakeTrashService { ExceptionToThrow = new OperationCanceledException() };
        var sut = new FileMoveService(trash, NullLogger<FileMoveService>.Instance);

        var result = await sut.ApplyAsync(
            [new SortDecision(trashed, SortAction.Left), new SortDecision(moved, SortAction.Right)],
            Targets(left: TargetFolder.Trash(), right: TargetFolder.At(targetDir)));

        Assert.Equal([moved], result.SucceededImages);
        Assert.Equal(trashed, Assert.Single(result.Errors).Image);
    }

    [Fact]
    public async Task ApplyAsync_WhenCancelled_ReturnsPartialSummaryInsteadOfThrowing()
    {
        var image = CreateSourceFile("a.jpg");
        var sut = new FileMoveService(new FakeTrashService(), NullLogger<FileMoveService>.Instance);

        var result = await sut.ApplyAsync(
            [new SortDecision(image, SortAction.Right)],
            Targets(right: TargetFolder.At(Path.Combine(_root, "target"))),
            new CancellationToken(canceled: true));

        Assert.Empty(result.SucceededImages);
        Assert.True(File.Exists(image.FullPath));
    }

    [Fact]
    public async Task ApplyAsync_WhenTargetNotConfigured_RecordsError_AndContinuesWithOthers()
    {
        var imageWithoutTarget = CreateSourceFile("a.jpg");
        var imageWithTarget = CreateSourceFile("b.jpg");
        var targetDir = Path.Combine(_root, "target");
        var sut = new FileMoveService(new FakeTrashService(), NullLogger<FileMoveService>.Instance);

        var result = await sut.ApplyAsync(
            [
                new SortDecision(imageWithoutTarget, SortAction.Left), // no left target configured
                new SortDecision(imageWithTarget, SortAction.Right),
            ],
            Targets(right: TargetFolder.At(targetDir)));

        Assert.Single(result.Errors);
        Assert.Equal(imageWithoutTarget, result.Errors[0].Image);
        Assert.Single(result.SucceededImages);
        Assert.Equal(imageWithTarget, result.SucceededImages[0]);
    }

    [Fact]
    public async Task ApplyAsync_WhenSourceFileMissing_RecordsErrorWithoutThrowing()
    {
        var missingImage = new ImageFile { FullPath = Path.Combine(_root, "missing.jpg"), FileName = "missing.jpg", SizeInBytes = 1 };
        var sut = new FileMoveService(new FakeTrashService(), NullLogger<FileMoveService>.Instance);

        var result = await sut.ApplyAsync([new SortDecision(missingImage, SortAction.Right)], Targets(right: TargetFolder.At(_root)));

        Assert.Single(result.Errors);
        Assert.Empty(result.SucceededImages);
    }

    [Fact]
    public async Task ApplyAsync_WhenDestinationFileAlreadyExists_RenamesWithSuffix()
    {
        var image = CreateSourceFile("a.jpg");
        var targetDir = Path.Combine(_root, "target");
        Directory.CreateDirectory(targetDir);
        File.WriteAllBytes(Path.Combine(targetDir, "a.jpg"), [9]);
        var sut = new FileMoveService(new FakeTrashService(), NullLogger<FileMoveService>.Instance);

        var result = await sut.ApplyAsync([new SortDecision(image, SortAction.Right)], Targets(right: TargetFolder.At(targetDir)));

        Assert.Single(result.SucceededImages);
        Assert.True(File.Exists(Path.Combine(targetDir, "a (1).jpg")));
        // The pre-existing file at the original destination name must survive untouched.
        Assert.Equal(9, File.ReadAllBytes(Path.Combine(targetDir, "a.jpg"))[0]);
    }

    [Fact]
    public async Task ApplyAsync_MovesFileToUpOrDownTarget()
    {
        var upImage = CreateSourceFile("up.jpg");
        var downImage = CreateSourceFile("down.jpg");
        var upDir = Path.Combine(_root, "up-target");
        var downDir = Path.Combine(_root, "down-target");
        var sut = new FileMoveService(new FakeTrashService(), NullLogger<FileMoveService>.Instance);

        var result = await sut.ApplyAsync(
            [
                new SortDecision(upImage, SortAction.Up),
                new SortDecision(downImage, SortAction.Down),
            ],
            Targets(up: TargetFolder.At(upDir), down: TargetFolder.At(downDir)));

        Assert.Empty(result.Errors);
        Assert.Equal(2, result.SucceededImages.Count);
        Assert.True(File.Exists(Path.Combine(upDir, "up.jpg")));
        Assert.True(File.Exists(Path.Combine(downDir, "down.jpg")));
    }
}
