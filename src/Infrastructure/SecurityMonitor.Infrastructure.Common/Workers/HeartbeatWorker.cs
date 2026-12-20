using System.Globalization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Interfaces;

namespace SecurityMonitor.Infrastructure.Common.Workers;

// Writes down every minute, and when the service stops, that it is running. On start it reports how long it
// was not running. A gap that began before the PC started means the PC was off, not that the service
// stopped, so it is not reported.
public sealed class HeartbeatWorker : BackgroundService
{
    private const string TimeFormat = "yyyy-MM-dd HH:mm:ss";

    private static readonly TimeSpan BeatInterval = TimeSpan.FromMinutes(1);
    private readonly IMonitorStateStore _state;
    private readonly INotifier _notifier;
    private readonly TimeProvider _time;
    private readonly TimeSpan _interval;
    private readonly Func<TimeSpan> _pcUptime;
    private readonly ILogger<HeartbeatWorker> _logger;

    public HeartbeatWorker(IMonitorStateStore state, INotifier notifier, TimeProvider time, ILogger<HeartbeatWorker> logger)
        : this(state, notifier, time, BeatInterval, () => TimeSpan.FromMilliseconds(Environment.TickCount64), logger)
    {
    }

    internal HeartbeatWorker(
        IMonitorStateStore state,
        INotifier notifier,
        TimeProvider time,
        TimeSpan interval,
        Func<TimeSpan> pcUptime,
        ILogger<HeartbeatWorker> logger)
    {
        _state = state;
        _notifier = notifier;
        _time = time;
        _interval = interval;
        _pcUptime = pcUptime;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await ReportGapAsync(ct);

        using var timer = new PeriodicTimer(_interval);

        try
        {
            do
                _state.SaveAliveAt(_time.GetUtcNow());
            while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The host is stopping.
        }
    }

    public override async Task StopAsync(CancellationToken ct)
    {
        await base.StopAsync(ct);

        _state.SaveAliveAt(_time.GetUtcNow());
    }

    private async Task ReportGapAsync(CancellationToken ct)
    {
        DateTimeOffset now = _time.GetUtcNow();
        DateTimeOffset pcStartedAt = now - _pcUptime();

        if (_state.Load().AliveAt is not DateTimeOffset lastAlive || lastAlive < pcStartedAt)
            return;

        string from = lastAlive.ToLocalTime().ToString(TimeFormat, CultureInfo.InvariantCulture);
        string to = now.ToLocalTime().ToString(TimeFormat, CultureInfo.InvariantCulture);
        _logger.LogWarning("The monitoring service was not running from {From} to {To}", from, to);

        try
        {
            await _notifier.NotifyWarningAsync(
                $"The monitoring service was not running from {from} to {to}. Failed logins in that time are reported now, without a photo.", ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Could not send the message about the time the service was not running");
        }
    }
}
