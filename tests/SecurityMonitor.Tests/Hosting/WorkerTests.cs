using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SecurityMonitor.Core.Configuration;
using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Services;
using SecurityMonitor.Infrastructure.Common.Hosting;
using SecurityMonitor.Infrastructure.Common.Notifications;
using SecurityMonitor.Tests.Fakes;
using SecurityMonitor.Tests.TestData;

namespace SecurityMonitor.Tests.Hosting;

public class WorkerTests
{
    private readonly FakeFailedLoginWatcher _watcher = new();
    private readonly FakeEvidenceStorage _storage = FakeEvidenceStorage.Working();
    private readonly FakeLogger<Worker> _logger = new();

    [Fact]
    public async Task StartAsync_StartsTheWatcherAndListens()
    {
        using Worker worker = CreateWorker(new WindowsFailedLoginClassifier());

        await worker.StartAsync(CancellationToken.None);

        await WaitUntilAsync(() => _watcher.IsStarted && _watcher.HasListeners);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task FailedLogin_GoesThroughTheMonitorToTheEvidence()
    {
        using Worker worker = CreateWorker(new WindowsFailedLoginClassifier());
        await worker.StartAsync(CancellationToken.None);
        await WaitUntilAsync(() => _watcher.HasListeners);

        _watcher.Raise(TestEvents.PinFailure());

        await WaitUntilAsync(() => _storage.Saved.Count == 1);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task StopAsync_StopsTheWatcherAndStopsListening()
    {
        using Worker worker = CreateWorker(new WindowsFailedLoginClassifier());
        await worker.StartAsync(CancellationToken.None);
        await WaitUntilAsync(() => _watcher.IsStarted);

        await worker.StopAsync(CancellationToken.None);

        Assert.False(_watcher.IsStarted);
        Assert.False(_watcher.HasListeners);
    }

    [Fact]
    public async Task MonitorThrows_ErrorIsLoggedAndTheWorkerKeepsListening()
    {
        using Worker worker = CreateWorker(FakeFailedLoginClassifier.ThatThrows());
        await worker.StartAsync(CancellationToken.None);
        await WaitUntilAsync(() => _watcher.HasListeners);

        _watcher.Raise(TestEvents.PinFailure());

        await WaitUntilAsync(() => _logger.Entries.Any(
            entry => entry.Level == LogLevel.Error && entry.Message == "Unexpected error while handling a failed login"));
        Assert.True(_watcher.HasListeners);
        await worker.StopAsync(CancellationToken.None);
    }

    private Worker CreateWorker(IFailedLoginClassifier classifier)
    {
        var monitor = new FailedLoginMonitor(
            classifier,
            new FailedLoginPolicy(new SecurityMonitorOptions { FailedAttemptsBeforeCapture = 1 }),
            FakeWebcamCapture.ThatFails("No camera found"),
            _storage,
            new NullNotifier(),
            new NotificationThrottle(TimeSpan.Zero),
            NullLogger<FailedLoginMonitor>.Instance);

        return new Worker(_watcher, monitor, _logger);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        while (!condition())
            await Task.Delay(20, timeout.Token);
    }
}