using System.Globalization;
using SecurityMonitor.Agent.Windows.Pipe;
using SecurityMonitor.Contracts.Agent;

namespace SecurityMonitor.Agent.Windows.Notifications;

// After the user unlocks, tells them about the incidents since the last report. The time moves on only
// after the service answered, so incidents missed because of no connection or an error are told later.
// The time is saved, so a restarted agent goes on from it.
internal sealed class AwayNotifier
{
    public const string Title = "Failed sign-in attempts while you were away";

    private readonly MonitorConnection _connection;
    private readonly IToastNotifier _toast;
    private readonly TimeProvider _time;
    private readonly ILogger<AwayNotifier> _logger;
    private readonly IReportedUntilStore _store;
    private DateTimeOffset _reportedUntil;

    public AwayNotifier(MonitorConnection connection, IToastNotifier toast, IReportedUntilStore store, TimeProvider time, ILogger<AwayNotifier> logger)
    {
        _connection = connection;
        _toast = toast;
        _store = store;
        _time = time;
        _logger = logger;
        _reportedUntil = store.Load() ?? time.GetUtcNow();
    }

    public async Task NotifyAsync(CancellationToken ct)
    {
        IMonitorForAgent? monitor = _connection.Current;

        if (monitor is null)
        {
            _logger.LogWarning("Not connected to the monitoring service, so incidents are reported after a later unlock");
            return;
        }

        DateTimeOffset now = _time.GetUtcNow();
        AwayReport report;

        try
        {
            report = await monitor.GetAwayReportAsync(_reportedUntil, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning("Could not ask the monitoring service about incidents, so they are reported after a later unlock: {Error}", ex.Message);
            return;
        }

        _reportedUntil = now;
        _store.Save(now);

        if (report.Incidents == 0)
            return;

        _toast.Show(Title, Describe(report));
        _logger.LogInformation("Notified the user about incidents: {Incidents}", report.Incidents);
    }

    private string Describe(AwayReport report)
    {
        DateTimeOffset last = TimeZoneInfo.ConvertTime(report.LastUtc!.Value, _time.LocalTimeZone);
        DateTimeOffset now = TimeZoneInfo.ConvertTime(_time.GetUtcNow(), _time.LocalTimeZone);
        string format = last.Date == now.Date ? "HH:mm" : "yyyy-MM-dd HH:mm";

        return $"{Count(report.Incidents, "incident")}, the last at {last.ToString(format, CultureInfo.InvariantCulture)} ({report.LastMethod}). " +
               $"{Count(report.PhotosSaved, "photo")} saved.";
    }

    private static string Count(int number, string noun) => number == 1 ? $"1 {noun}" : $"{number} {noun}s";
}
