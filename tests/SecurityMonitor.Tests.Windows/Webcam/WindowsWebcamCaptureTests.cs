using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Models;
using SecurityMonitor.Infrastructure.Windows.Webcam;
using SecurityMonitor.Tests.Windows.Fakes;

namespace SecurityMonitor.Tests.Windows.Webcam;

public sealed class WindowsWebcamCaptureTests
{
    private static readonly TakenPhoto Photo = new([0xFF, 0xD8, 0xFF], "Test Camera");

    private readonly FakeLogger<WindowsWebcamCapture> _logger = new();

    [Fact]
    public async Task CaptureAsync_PhotoTaken_ReturnsIt()
    {
        CaptureResult result = await Capture(_ => Task.FromResult<TakenPhoto?>(Photo)).CaptureAsync();

        Assert.Equal(CaptureResult.Succeeded(Photo.Jpeg), result);
        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Information && entry.Message.Contains("Test Camera"));
    }

    [Fact]
    public async Task CaptureAsync_NoCamera_SaysSo()
    {
        CaptureResult result = await Capture(_ => Task.FromResult<TakenPhoto?>(null)).CaptureAsync();

        Assert.Equal(CaptureResult.Failed("No camera found"), result);
    }

    [Fact]
    public async Task CaptureAsync_AccessDenied_SaysWhereToAllowIt()
    {
        CaptureResult result = await Capture(_ => throw new UnauthorizedAccessException()).CaptureAsync();

        Assert.False(result.Success);
        Assert.Contains("Privacy & security > Camera", result.FailureReason);
    }

    [Fact]
    public async Task CaptureAsync_OtherError_ReturnsTheMessageAndLogsIt()
    {
        CaptureResult result = await Capture(_ => throw new InvalidOperationException("The camera is in use")).CaptureAsync();

        Assert.Equal(CaptureResult.Failed("Camera error: The camera is in use"), result);
        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task CaptureAsync_Canceled_Throws() =>
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => Capture(_ => throw new OperationCanceledException()).CaptureAsync());

    [Fact]
    public async Task CaptureAsync_TwoAtOnce_TakeTurns()
    {
        var release = new TaskCompletionSource();
        int calls = 0;
        using WindowsWebcamCapture capture = Capture(async _ =>
        {
            Interlocked.Increment(ref calls);
            await release.Task;
            return Photo;
        });

        Task<CaptureResult> first = capture.CaptureAsync();
        Task<CaptureResult> second = capture.CaptureAsync();
        await Task.Delay(100);
        Assert.Equal(1, Volatile.Read(ref calls));

        release.SetResult();
        await Task.WhenAll(first, second);
        Assert.Equal(2, calls);
    }

    private WindowsWebcamCapture Capture(Func<CancellationToken, Task<TakenPhoto?>> takePhoto) => new(takePhoto, _logger);
}