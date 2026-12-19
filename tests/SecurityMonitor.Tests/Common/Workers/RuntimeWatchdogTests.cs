using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Infrastructure.Common.Workers;
using SecurityMonitor.Tests.Fakes;

namespace SecurityMonitor.Tests.Common.Workers;

public sealed class RuntimeWatchdogTests : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(20);

    // Plays the part of the runtime folder, so a test can "remove the runtime" by deleting it.
    private readonly string _runtimeDirectory = Path.Combine(Path.GetTempPath(), $"SecurityMonitor.Tests.{Guid.NewGuid():N}");
    private readonly FakeLogger<RuntimeWatchdog> _logger = new();
    private readonly ConcurrentQueue<int> _exitCodes = new();

    public RuntimeWatchdogTests() => Directory.CreateDirectory(_runtimeDirectory);

    public void Dispose()
    {
        if (Directory.Exists(_runtimeDirectory))
            Directory.Delete(_runtimeDirectory, recursive: true);
    }

    [Fact]
    public async Task RuntimeRemoved_ExitsWithAnError()
    {
        using RuntimeWatchdog watchdog = CreateWatchdog();
        await watchdog.StartAsync(CancellationToken.None);

        Directory.Delete(_runtimeDirectory);

        await WaitUntilAsync(() => !_exitCodes.IsEmpty);
        Assert.Equal(1, Assert.Single(_exitCodes));
        await watchdog.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task RuntimeRemoved_TellsWhyInTheLog()
    {
        using RuntimeWatchdog watchdog = CreateWatchdog();
        await watchdog.StartAsync(CancellationToken.None);

        Directory.Delete(_runtimeDirectory);

        await WaitUntilAsync(() => !_exitCodes.IsEmpty);
        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Critical && entry.Message.Contains(_runtimeDirectory));
        await watchdog.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task RuntimeStillThere_KeepsRunning()
    {
        using RuntimeWatchdog watchdog = CreateWatchdog();
        await watchdog.StartAsync(CancellationToken.None);

        await Task.Delay(Interval * 10);

        Assert.Empty(_exitCodes);
        Assert.False(watchdog.ExecuteTask!.IsCompleted);
        await watchdog.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task StopAsync_EndsTheWatchdogWithoutExiting()
    {
        using RuntimeWatchdog watchdog = CreateWatchdog();
        await watchdog.StartAsync(CancellationToken.None);
        // Give it time to start waiting for the next check, as it would in a running service.
        await Task.Delay(Interval * 3);

        await watchdog.StopAsync(CancellationToken.None);

        Assert.True(watchdog.ExecuteTask!.IsCompleted);
        Assert.False(watchdog.ExecuteTask.IsFaulted);
        Assert.Empty(_exitCodes);
    }

    private RuntimeWatchdog CreateWatchdog() => new(_runtimeDirectory, Interval, _exitCodes.Enqueue, _logger);

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        while (!condition())
            await Task.Delay(20, timeout.Token);
    }
}