using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SecurityMonitor.Agent.Windows.Notifications;
using SecurityMonitor.Agent.Windows.Pipe;
using SecurityMonitor.Agent.Windows.Workers;
using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Tests.Agent.Windows.Fakes;

namespace SecurityMonitor.Tests.Agent.Windows.Workers;

public sealed class SessionWatcherTests
{
    private static readonly DateTimeOffset Started = new(2026, 12, 17, 18, 0, 0, TimeSpan.Zero);

    private readonly FakeSessionUnlocks _unlocks = new();
    private readonly FakeMonitorForAgent _monitor = new() { Report = new AwayReport(1, 0, Started.AddMinutes(5), "Pin") };
    private readonly FakeToastNotifier _toast = new();
    private readonly MonitorConnection _connection = new();
    private readonly FakeLogger<SessionWatcher> _logger = new();

    [Fact]
    public async Task Unlock_TellsTheUserWhatHappened()
    {
        _connection.Set(_monitor);
        using SessionWatcher watcher = await StartWatcherAsync();

        _unlocks.Unlock();

        await WaitUntilAsync(() => _toast.Shown.Count == 1);
        await watcher.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task MonitorConnects_TellsTheUserWhatHappened()
    {
        using SessionWatcher watcher = await StartWatcherAsync();

        _connection.Set(_monitor);

        await WaitUntilAsync(() => _toast.Shown.Count == 1);
        await watcher.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task ToastCannotBeShown_IsLoggedAndTheWatcherGoesOn()
    {
        _toast.Error = new InvalidOperationException("Notifications are turned off");
        _connection.Set(_monitor);
        using SessionWatcher watcher = await StartWatcherAsync();

        _unlocks.Unlock();

        await WaitUntilAsync(() => _logger.Entries.Any(
            entry => entry.Level == LogLevel.Error && entry.Message == "Could not notify the user about incidents"));
        Assert.True(_unlocks.HasListeners);
        await watcher.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task StopAsync_StopsListening()
    {
        using SessionWatcher watcher = await StartWatcherAsync();

        await watcher.StopAsync(CancellationToken.None);

        Assert.False(_unlocks.HasListeners);
    }

    // Waits for the unlock listener, which the watcher adds after the connection listener.
    private async Task<SessionWatcher> StartWatcherAsync()
    {
        var notifier = new AwayNotifier(
            _connection,
            _toast,
            new FakeReportedUntilStore { Saved = Started },
            new FakeTimeProvider { UtcNow = Started.AddHours(1) },
            NullLogger<AwayNotifier>.Instance);
        var watcher = new SessionWatcher(_unlocks, notifier, _connection, _logger);

        await watcher.StartAsync(CancellationToken.None);
        await WaitUntilAsync(() => _unlocks.HasListeners);
        return watcher;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        while (!condition())
            await Task.Delay(20, timeout.Token);
    }
}