using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Infrastructure.Linux.Journal;

public sealed class LinuxFailedLoginWatcher : IFailedLoginWatcher
{
    private readonly ILogger<LinuxFailedLoginWatcher> _logger;
    private readonly IJournal _journal;
    private readonly bool _isRoot;

    public LinuxFailedLoginWatcher(ILogger<LinuxFailedLoginWatcher> logger, IMonitorStateStore state)
        : this(logger, new JournalFollower(logger, "Failed logins", state), Environment.IsPrivilegedProcess)
    {
    }

    // Lets a test hand the watcher journal lines and decide whether it runs as root.
    internal LinuxFailedLoginWatcher(ILogger<LinuxFailedLoginWatcher> logger, IJournal journal, bool isRoot)
    {
        _logger = logger;
        _journal = journal;
        _isRoot = isRoot;
    }

    public event EventHandler<FailedLoginEvent>? FailedLoginDetected;
    public event EventHandler<Exception>? ProcessingFailed;

    public void Start()
    {
        if (!_isRoot)
            _logger.LogWarning("Not running as root: failed logins on the login screen will not be visible. Run the app with sudo.");

        _journal.Start(OnLine);
        _logger.LogInformation("Watching the system journal for failed logins (PAM authentication failures)");
    }

    public void Stop()
    {
        _journal.Stop();
        _logger.LogInformation("Stopped watching the system journal");
    }

    public void Dispose() => _journal.Dispose();

    private void OnLine(string line)
    {
        LinuxFailedLoginEvent? loginEvent;
        try
        {
            loginEvent = JournalEntryParser.TryParse(line);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process a journal entry");
            ProcessingFailed?.Invoke(this, ex);
            return;
        }

        if (loginEvent is not null)
            FailedLoginDetected?.Invoke(this, loginEvent);
    }
}