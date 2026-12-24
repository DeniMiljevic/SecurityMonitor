using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SecurityMonitor.Core.Configuration;
using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Services;
using SecurityMonitor.Infrastructure.Common.Hosting;
using SecurityMonitor.Infrastructure.Common.Notifications;
using SecurityMonitor.Infrastructure.Common.Workers;
using SecurityMonitor.Tests.Fakes;
using SecurityMonitor.Tests.TestData;

namespace SecurityMonitor.Tests.Common.Workers;

public class WorkerTests
{
    private readonly FakeFailedLoginWatcher _watcher = new();
    private readonly FakeEvidenceStorage _storage = FakeEvidenceStorage.Working();
    private readonly FakeTimeProvider _time = new();
    private readonly FakeLogger<Worker> _logger = new();
    private readonly ProcessingHealth _health = new();

    [Fact]
    public async Task StartAsync_StartsTheWatcherAndListens()
    {
        using Worker worker = CreateWorker(new WindowsFailedLoginClassifier(), FakeNotifier.Working());

        await worker.StartAsync(CancellationToken.None);

        await WaitUntilAsync(() => _watcher.IsStarted && _watcher.HasListeners);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task FailedLogin_GoesThroughTheMonitorToTheEvidence()
    {
        using Worker worker = await StartWorkerAsync();

        _watcher.Raise(TestEvents.PinFailure());

        await WaitUntilAsync(() => _storage.Saved.Count == 1);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task StopAsync_StopsTheWatcherAndStopsListening()
    {
        using Worker worker = await StartWorkerAsync();

        await worker.StopAsync(CancellationToken.None);

        Assert.False(_watcher.IsStarted);
        Assert.False(_watcher.HasListeners);
    }

    [Fact]
    public async Task MonitorThrows_ErrorIsLoggedAndTheWorkerKeepsListening()
    {
        using Worker worker = await StartWorkerAsync(classifier: FakeFailedLoginClassifier.ThatThrows());

        _watcher.Raise(TestEvents.PinFailure());

        await WaitUntilAsync(() => _logger.Entries.Any(
            entry => entry.Level == LogLevel.Error && entry.Message == "Unexpected error while handling a failed login"));
        Assert.True(_watcher.HasListeners);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task ProcessingFails_SendsAWarning()
    {
        var notifier = FakeNotifier.Working();
        using Worker worker = await StartWorkerAsync(notifier: notifier);

        _watcher.RaiseProcessingFailed(new FileNotFoundException("Could not load System.Xml.XDocument"));

        await WaitUntilAsync(() => notifier.Warnings.Count == 1);
        Assert.Contains("could not be processed", notifier.Warnings[0]);
        Assert.Contains("Could not load System.Xml.XDocument", notifier.Warnings[0]);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task ProcessingFailsAgainWithinAnHour_SendsNoSecondWarning()
    {
        var notifier = FakeNotifier.Working();
        using Worker worker = await StartWorkerAsync(notifier: notifier);

        _watcher.RaiseProcessingFailed(new InvalidOperationException("First"));
        await WaitUntilAsync(() => notifier.Warnings.Count == 1);
        _time.Now += TimeSpan.FromMinutes(59);
        _watcher.RaiseProcessingFailed(new InvalidOperationException("Second"));

        Assert.Equal(1, notifier.WarningAttempts);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task ProcessingFailsAgainAfterAnHour_SendsAnotherWarning()
    {
        var notifier = FakeNotifier.Working();
        using Worker worker = await StartWorkerAsync(notifier: notifier);

        _watcher.RaiseProcessingFailed(new InvalidOperationException("First"));
        await WaitUntilAsync(() => notifier.Warnings.Count == 1);
        _time.Now += TimeSpan.FromHours(1);
        _watcher.RaiseProcessingFailed(new InvalidOperationException("Second"));

        await WaitUntilAsync(() => notifier.Warnings.Count == 2);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task WarningCannotBeSent_IsLoggedAndTheWorkerKeepsListening()
    {
        using Worker worker = await StartWorkerAsync(notifier: FakeNotifier.ThatThrows());

        _watcher.RaiseProcessingFailed(new InvalidOperationException("Broken"));

        await WaitUntilAsync(() => _logger.Entries.Any(entry => entry.Level == LogLevel.Error));
        Assert.True(_watcher.HasListeners);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task HostStopsDuringTheCapture_IsNotLoggedAsAnError()
    {
        var webcam = FakeWebcamCapture.ThatIsCanceled();
        using Worker worker = await StartWorkerAsync(webcam: webcam);

        _watcher.Raise(TestEvents.PinFailure());

        await WaitUntilAsync(() => webcam.CallCount == 1);
        await Task.Delay(50);
        Assert.DoesNotContain(_logger.Entries, entry => entry.Level == LogLevel.Error);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task HostStopsWhileWarning_IsNotLoggedAsAnError()
    {
        var notifier = FakeNotifier.ThatIsCanceled();
        using Worker worker = await StartWorkerAsync(notifier: notifier);

        _watcher.RaiseProcessingFailed(new InvalidOperationException("Broken"));

        await WaitUntilAsync(() => notifier.WarningAttempts == 1);
        await Task.Delay(50);
        Assert.DoesNotContain(_logger.Entries, entry => entry.Level == LogLevel.Error);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task ProcessingFails_IsRememberedAsAProblem()
    {
        using Worker worker = await StartWorkerAsync();

        _watcher.RaiseProcessingFailed(new InvalidOperationException("Broken"));

        Assert.Equal(new ProcessingProblem(_time.Now, "InvalidOperationException: Broken"), _health.Problem);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task FailedLoginReadAfterAProblem_ClearsIt()
    {
        using Worker worker = await StartWorkerAsync();
        _watcher.RaiseProcessingFailed(new InvalidOperationException("Broken"));

        _watcher.Raise(TestEvents.PinFailure());

        Assert.Null(_health.Problem);
        await worker.StopAsync(CancellationToken.None);
    }

    private async Task<Worker> StartWorkerAsync(IFailedLoginClassifier? classifier = null, INotifier? notifier = null, FakeWebcamCapture? webcam = null)
    {
        Worker worker = CreateWorker(classifier ?? new WindowsFailedLoginClassifier(), notifier ?? FakeNotifier.Working(), webcam);
        await worker.StartAsync(CancellationToken.None);
        await WaitUntilAsync(() => _watcher.IsStarted);
        return worker;
    }

    private Worker CreateWorker(IFailedLoginClassifier classifier, INotifier notifier, FakeWebcamCapture? webcam = null)
    {
        var monitor = new FailedLoginMonitor(
            classifier,
            new FailedLoginPolicy(new SecurityMonitorOptions { FailedAttemptsBeforeCapture = 1 }),
            webcam ?? FakeWebcamCapture.ThatFails("No camera found"),
            FakeLockedSessionReader.Nobody(),
            _storage,
            new NullNotifier(),
            new NotificationThrottle(TimeSpan.Zero),
            new FakeTimeProvider { Now = TestEvents.BaseTime },
            NullLogger<FailedLoginMonitor>.Instance);

        return new Worker(_watcher, monitor, notifier, _health, _time, _logger);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        while (!condition())
            await Task.Delay(20, timeout.Token);
    }
}