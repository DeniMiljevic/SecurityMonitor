using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Infrastructure.Windows.WindowsEventLog;

// Only connects the Security log to FailedLoginXml and SecurityLogPosition, which are tested.
// Checked by hand: a failed net use shows as an ignored failed logon in the log, a wrong PIN typed while the
// service was stopped is read when it starts again, and new wrong PINs keep coming after that.
[ExcludeFromCodeCoverage]
public sealed class WindowsFailedLoginWatcher : IFailedLoginWatcher
{
    private const string SecurityLogName = "Security";
    private const string FailedLogonQuery = "*[System[(EventID=4625)]]";

    private readonly IMonitorStateStore _state;
    private readonly ILogger<WindowsFailedLoginWatcher> _logger;
    private EventLogWatcher? _watcher;

    public WindowsFailedLoginWatcher(IMonitorStateStore state, ILogger<WindowsFailedLoginWatcher> logger)
    {
        _state = state;
        _logger = logger;
    }

    public event EventHandler<FailedLoginEvent>? FailedLoginDetected;
    public event EventHandler<Exception>? ProcessingFailed;

    public void Start()
    {
        if (_watcher is not null)
            return;

        try
        {
            _watcher = Watch(StartPosition());
        }
        catch (UnauthorizedAccessException)
        {
            _logger.LogError("Access to the Security log was denied. Run the app as administrator.");
            throw;
        }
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

    private long StartPosition()
    {
        (long after, bool logWasCleared) = SecurityLogPosition.Choose(_state.Load().ReadPosition, NewestFailedLogon());

        if (logWasCleared)
            _logger.LogWarning("The Security log was cleared since the service last read it, so every failed logon in it is read");

        // Saved at once, so a failed logon written before the next one is read is not skipped after a restart.
        _state.SaveReadPosition(after.ToString(CultureInfo.InvariantCulture));
        return after;
    }

    private static long? NewestFailedLogon()
    {
        var query = new EventLogQuery(SecurityLogName, PathType.LogName, FailedLogonQuery) { ReverseDirection = true };
        using var reader = new EventLogReader(query);
        using EventRecord? newest = reader.ReadEvent();

        return newest?.RecordId;
    }

    // Reads the failed logons after the bookmark that are already in the log, then the new ones as they come.
    // Without a bookmark it reads every failed logon in the log.
    private EventLogWatcher Watch(long after)
    {
        EventBookmark? bookmark = BookmarkOf(after);
        if (bookmark is null && after != 0)
            _logger.LogWarning("Record {RecordId} is no longer in the Security log, so every failed logon in it is read", after);

        var query = new EventLogQuery(SecurityLogName, PathType.LogName, FailedLogonQuery);
        var watcher = new EventLogWatcher(query, bookmark, readExistingEvents: true);
        watcher.EventRecordWritten += OnEventRecordWritten;

        try
        {
            watcher.Enabled = true;
        }
        catch
        {
            watcher.Dispose();
            throw;
        }

        _logger.LogInformation("Watching the Security log for failed logons (Event ID 4625) after record {RecordId}", after);
        return watcher;
    }

    private static EventBookmark? BookmarkOf(long recordId)
    {
        if (recordId == 0)
            return null;

        var query = new EventLogQuery(SecurityLogName, PathType.LogName, SecurityLogPosition.QueryFor(recordId));
        using var reader = new EventLogReader(query);
        using EventRecord? record = reader.ReadEvent();

        return record?.Bookmark;
    }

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

            if (record.RecordId is long recordId)
                _state.SaveReadPosition(recordId.ToString(CultureInfo.InvariantCulture));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process a 4625 event");
            ProcessingFailed?.Invoke(this, ex);
        }
    }
}