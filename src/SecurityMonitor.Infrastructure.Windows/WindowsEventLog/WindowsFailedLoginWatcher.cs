using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Eventing.Reader;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Infrastructure.Windows.WindowsEventLog;

// Only connects the Security log to FailedLoginXml, which is tested with real entries.
// Checked by hand: a failed net use shows as an ignored failed logon in the log.
[ExcludeFromCodeCoverage]
public sealed class WindowsFailedLoginWatcher : IFailedLoginWatcher
{
    private const string SecurityLogName = "Security";
    private const string FailedLogonQuery = "*[System[(EventID=4625)]]";

    private readonly ILogger<WindowsFailedLoginWatcher> _logger;
    private EventLogWatcher? _watcher;

    public WindowsFailedLoginWatcher(ILogger<WindowsFailedLoginWatcher> logger) =>
        _logger = logger;

    public event EventHandler<FailedLoginEvent>? FailedLoginDetected;
    public event EventHandler<Exception>? ProcessingFailed;

    public void Start()
    {
        if (_watcher is not null)
            return;

        var query = new EventLogQuery(SecurityLogName, PathType.LogName, FailedLogonQuery);
        var watcher = new EventLogWatcher(query);
        watcher.EventRecordWritten += OnEventRecordWritten;

        try
        {
            watcher.Enabled = true;
        }
        catch (UnauthorizedAccessException)
        {
            watcher.Dispose();
            _logger.LogError("Access to the Security log was denied. Run the app as administrator.");
            throw;
        }

        _watcher = watcher;
        _logger.LogInformation("Watching the Security log for failed logons (Event ID 4625)");
    }

    public void Stop()
    {
        if (_watcher is null)
            return;

        _watcher.Enabled = false;
        _watcher.EventRecordWritten -= OnEventRecordWritten;
        _watcher.Dispose();
        _watcher = null;

        _logger.LogInformation("Stopped watching the Security log");
    }

    public void Dispose() => Stop();

    private void OnEventRecordWritten(object? sender, EventRecordWrittenEventArgs e)
    {
        try
        {
            if (e.EventException is not null)
            {
                _logger.LogError(e.EventException, "The event log reported an error");
                ProcessingFailed?.Invoke(this, e.EventException);
                return;
            }

            using EventRecord? record = e.EventRecord;
            if (record is null)
                return;

            FailedLoginEvent loginEvent = FailedLoginXml.Parse(record.ToXml());
            FailedLoginDetected?.Invoke(this, loginEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process a 4625 event");
            ProcessingFailed?.Invoke(this, ex);
        }
    }
}