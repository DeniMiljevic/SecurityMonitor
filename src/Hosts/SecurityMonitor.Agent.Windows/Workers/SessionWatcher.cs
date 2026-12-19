using SecurityMonitor.Agent.Windows.Notifications;
using SecurityMonitor.Agent.Windows.Pipe;
using SecurityMonitor.Agent.Windows.Sessions;

namespace SecurityMonitor.Agent.Windows.Workers;

internal sealed class SessionWatcher : BackgroundService
{
    private readonly ISessionUnlocks _unlocks;
    private readonly AwayNotifier _notifier;
    private readonly MonitorConnection _connection;
    private readonly ILogger<SessionWatcher> _logger;

    public SessionWatcher(ISessionUnlocks unlocks, AwayNotifier notifier, MonitorConnection connection, ILogger<SessionWatcher> logger)
    {
        _unlocks = unlocks;
        _notifier = notifier;
        _connection = connection;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        void Notify() => _ = NotifyAsync(ct);

        _connection.Connected += Notify;
        _unlocks.Unlocked += Notify;
        _logger.LogInformation("Watching for session unlocks");

        try
        {
            await Task.Delay(Timeout.Infinite, ct);
        }
        catch (OperationCanceledException)
        {
            // The agent is stopping.
        }
        finally
        {
            _unlocks.Unlocked -= Notify;
            _connection.Connected -= Notify;
        }
    }

    private async Task NotifyAsync(CancellationToken ct)
    {
        try
        {
            await _notifier.NotifyAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The agent is stopping.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not notify the user about incidents");
        }
    }
}