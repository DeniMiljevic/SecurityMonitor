namespace SecurityMonitor.Infrastructure.Linux.Journal;

// What a login watcher needs from the system journal, so that a test can hand it lines without journalctl.
internal interface IJournal : IDisposable
{
    void Start(Action<string> onLine);

    void Stop();
}
