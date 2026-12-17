using SecurityMonitor.Infrastructure.Linux.Journal;

namespace SecurityMonitor.Tests.Fakes;

internal sealed class FakeJournal : IJournal
{
    private Action<string>? _onLine;

    public bool IsStarted => _onLine is not null;

    public bool IsDisposed { get; private set; }

    public void Start(Action<string> onLine) => _onLine = onLine;

    public void Stop() => _onLine = null;

    public void Dispose()
    {
        _onLine = null;
        IsDisposed = true;
    }

    // Plays the part of journalctl printing an entry.
    public void Write(string line) => _onLine?.Invoke(line);
}
