using Microsoft.Win32;
using SecurityMonitor.Agent.Windows.Notifications;
using SecurityMonitor.Agent.Windows.Pipe;

namespace SecurityMonitor.Agent.Windows.Workers;

internal sealed class SessionWatcher : BackgroundService
{
    private readonly AwayNotifier _notifier;
    private readonly MonitorConnection _connection;
    private readonly ILogger<SessionWatcher> _logger;

    public SessionWatcher(AwayNotifier notifier, MonitorConnection connection, ILogger<SessionWatcher> logger)
    {
        _notifier = notifier;
        _connection = connection;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionUnlock)
                _ = NotifyAsync(ct);
        }

        void OnConnected() => _ = NotifyAsync(ct);

        SystemEvents.SessionSwitch += OnSessionSwitch;
        _connection.Connected += OnConnected;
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
            _connection.Connected -= OnConnected;
            SystemEvents.SessionSwitch -= OnSessionSwitch;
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
            // The agent is stopping
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not notify the user about incidents");
        }
    }
}
