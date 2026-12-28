using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using PhotoSorter.Core.Services.Implementations;
using PhotoSorter.Tests.TestDoubles;

namespace PhotoSorter.Tests.Services;

public sealed class ImageCacheTests
{
    [Fact]
    public async Task GetAsync_DecodesOnce_ThenServesFromCache()
    {
        var decoder = new FakeImageDecoder { Result = [9, 9, 9] };
        var sut = new ImageCache(decoder, NullLogger<ImageCache>.Instance);

        var first = await sut.GetAsync("/a.jpg");
        var second = await sut.GetAsync("/a.jpg");

        Assert.Equal(decoder.Result, first);
        Assert.Same(first, second); // same cached array instance, not re-decoded
        Assert.Single(decoder.RequestedPaths);
    }

    [Fact]
    public async Task UpdateWindow_EvictsEntriesNotInTheNewWindow()
    {
        var decoder = new FakeImageDecoder();
        var sut = new ImageCache(decoder, NullLogger<ImageCache>.Instance);
        await sut.GetAsync("/a.jpg");
        await sut.GetAsync("/b.jpg");

        sut.UpdateWindow(["/b.jpg"]);
        decoder.ClearRequests();

        // "/a.jpg" was evicted, so fetching it again must decode again; "/b.jpg" stays cached.
        await sut.GetAsync("/a.jpg");
        await sut.GetAsync("/b.jpg");

        Assert.Equal(["/a.jpg"], decoder.RequestedPaths);
    }

    [Fact]
    public async Task UpdateWindow_PreloadsUncachedPathsInBackground()
    {
        var decoder = new FakeImageDecoder();
        var sut = new ImageCache(decoder, NullLogger<ImageCache>.Instance);

        sut.UpdateWindow(["/a.jpg", "/b.jpg"]);
        await Task.Delay(50); // preloading is fire-and-forget

        Assert.Contains("/a.jpg", decoder.RequestedPaths);
        Assert.Contains("/b.jpg", decoder.RequestedPaths);
    }

    [Fact]
    public async Task UpdateWindow_WithPathAlreadyCached_DoesNotRedecodeIt()
    {
        var decoder = new FakeImageDecoder();
        var sut = new ImageCache(decoder, NullLogger<ImageCache>.Instance);
        await sut.GetAsync("/a.jpg");
        decoder.ClearRequests();

        sut.UpdateWindow(["/a.jpg"]);
        await Task.Delay(50);

        Assert.Empty(decoder.RequestedPaths);
    }

    [Fact]
    public async Task GetAsync_WhileSamePathIsStillPreloading_AwaitsThatDecodeInsteadOfStartingAnother()
    {
        var decoder = new FakeImageDecoder { Gate = new TaskCompletionSource() };
        var sut = new ImageCache(decoder, NullLogger<ImageCache>.Instance);

        sut.UpdateWindow(["/a.jpg"]);
        var pending = sut.GetAsync("/a.jpg");
        decoder.Gate.SetResult();

        Assert.Equal(decoder.Result, await pending);
        Assert.Single(decoder.RequestedPaths);
    }

    [Fact]
    public async Task UpdateWindow_CancelsInFlightDecodeOfEvictedPath()
    {
        var decoder = new FakeImageDecoder { Gate = new TaskCompletionSource() };
        var sut = new ImageCache(decoder, NullLogger<ImageCache>.Instance);
        sut.UpdateWindow(["/a.jpg"]);
        await Task.Delay(50);

        sut.UpdateWindow(["/b.jpg"]);

        Assert.True(decoder.Tokens[0].IsCancellationRequested);
    }

    [Fact]
    public async Task UpdateWindow_RunsAtMostTwoDecodesAtOnce_InListOrder()
    {
        var decoder = new FakeImageDecoder { Gate = new TaskCompletionSource() };
        var sut = new ImageCache(decoder, NullLogger<ImageCache>.Instance);

        sut.UpdateWindow(["/current.jpg", "/next.jpg", "/previous.jpg"]);
        await Task.Delay(50);

        Assert.Equal(["/current.jpg", "/next.jpg"], decoder.RequestedPaths);

        decoder.Gate.SetResult();
        await sut.GetAsync("/previous.jpg");
        Assert.Contains("/previous.jpg", decoder.RequestedPaths);
    }

    [Fact]
    public async Task UpdateWindow_PreloadsFullQuality_WhichIsThenServedFromCache()
    {
        var decoder = new FakeImageDecoder { FullQualityResult = [7] };
        var sut = new ImageCache(decoder, NullLogger<ImageCache>.Instance);

        sut.UpdateWindow(["/a.arw", "/b.arw"]);

        Assert.Equal([7], await sut.GetFullQualityAsync("/a.arw"));
        Assert.Equal([7], await sut.GetFullQualityAsync("/b.arw"));
        Assert.Equal(["/a.arw", "/b.arw"], decoder.FullQualityRequests.Order());
    }

    [Fact]
    public async Task GetFullQualityAsync_TakesPriorityOverPreloading()
    {
        var gate = new TaskCompletionSource();
        var decoder = new FakeImageDecoder { FullQualityResult = [7], FullQualityGate = gate };
        var sut = new ImageCache(decoder, NullLogger<ImageCache>.Instance);
        var window = Enumerable.Range(0, 10).Select(i => $"/{i}.arw").ToList();
        var workers = Math.Clamp(Environment.ProcessorCount / 4, 1, 3);

        sut.UpdateWindow(window);
        Assert.True(SpinWait.SpinUntil(() => decoder.FullQualityRequests.Count == workers, 5000));
        var urgent = sut.GetFullQualityAsync("/9.arw");
        gate.SetResult();
        await urgent;

        // Only what was already running, plus what other workers picked up at the same moment, may come first.
        Assert.InRange(decoder.FullQualityRequests.ToList().IndexOf("/9.arw"), workers, (2 * workers) - 1);
    }

    [Fact]
    public async Task UpdateWindow_CancelsFullQualityLoadsOfEvictedImages()
    {
        var decoder = new FakeImageDecoder { FullQualityGate = new TaskCompletionSource() };
        var sut = new ImageCache(decoder, NullLogger<ImageCache>.Instance);
        var pending = sut.GetFullQualityAsync("/a.arw");

        sut.UpdateWindow([]);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    [Fact]
    public async Task GetFullQualityAsync_AfterFailure_Retries()
    {
        var decoder = new FakeImageDecoder { FullQualityResult = [7], FullQualityExceptionToThrow = new IOException("locked") };
        var sut = new ImageCache(decoder, NullLogger<ImageCache>.Instance);
        await Assert.ThrowsAsync<IOException>(() => sut.GetFullQualityAsync("/a.arw"));

        decoder.FullQualityExceptionToThrow = null;

        Assert.Equal([7], await sut.GetFullQualityAsync("/a.arw"));
    }
}
