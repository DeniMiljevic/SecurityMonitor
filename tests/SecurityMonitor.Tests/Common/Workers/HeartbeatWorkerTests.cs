using System.Globalization;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Models;
using SecurityMonitor.Infrastructure.Common.Workers;
using SecurityMonitor.Tests.Fakes;

namespace SecurityMonitor.Tests.Common.Workers;

public sealed class HeartbeatWorkerTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan PcUptime = TimeSpan.FromHours(1);

    private readonly FakeMonitorStateStore _state = new();
    private readonly FakeTimeProvider _time = new();
    private readonly FakeLogger<HeartbeatWorker> _logger = new();

    [Fact]
    public async Task StoppedWhileThePcRan_ReportsTheGap()
    {
        DateTimeOffset lastAlive = _time.Now - TimeSpan.FromMinutes(2);
        _state.State = MonitorState.Empty with { AliveAt = lastAlive };
        var notifier = FakeNotifier.Working();

        using HeartbeatWorker worker = await StartAsync(notifier);

        await WaitUntilAsync(() => _state.State.AliveAt == _time.Now);
        string warning = Assert.Single(notifier.Warnings);
        Assert.Contains($"from {Local(lastAlive)} to {Local(_time.Now)}", warning);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task PcWasOff_ReportsNothing()
    {
        _state.State = MonitorState.Empty with { AliveAt = _time.Now - PcUptime - TimeSpan.FromHours(8) };
        var notifier = FakeNotifier.Working();

        using HeartbeatWorker worker = await StartAsync(notifier);

        await WaitUntilAsync(() => _state.State.AliveAt == _time.Now);
        Assert.Empty(notifier.Warnings);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task FirstStart_ReportsNothing()
    {
        var notifier = FakeNotifier.Working();

        using HeartbeatWorker worker = await StartAsync(notifier);

        await WaitUntilAsync(() => _state.State.AliveAt == _time.Now);
        Assert.Empty(notifier.Warnings);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Stop_WritesTheMomentOfTheStop()
    {
        using HeartbeatWorker worker = await StartAsync(FakeNotifier.Working());
        await WaitUntilAsync(() => _state.State.AliveAt == _time.Now);

        _time.Now += TimeSpan.FromSeconds(30);
        await worker.StopAsync(CancellationToken.None);

        Assert.Equal(_time.Now, _state.State.AliveAt);
    }

    [Fact]
    public async Task MessageCannotBeSent_LogsAnErrorAndKeepsBeating()
    {
        _state.State = MonitorState.Empty with { AliveAt = _time.Now - TimeSpan.FromMinutes(2) };

        using HeartbeatWorker worker = await StartAsync(FakeNotifier.ThatThrows());

        await WaitUntilAsync(() => _state.State.AliveAt == _time.Now);
        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Error);
        await worker.StopAsync(CancellationToken.None);
    }

    private async Task<HeartbeatWorker> StartAsync(FakeNotifier notifier)
    {
        var worker = new HeartbeatWorker(_state, notifier, _time, Interval, () => PcUptime, _logger);
        await worker.StartAsync(CancellationToken.None);
        return worker;
    }

    private static string Local(DateTimeOffset time) =>
        time.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        while (!condition())
            await Task.Delay(20, timeout.Token);
    }
}