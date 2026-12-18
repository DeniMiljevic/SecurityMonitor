using SecurityMonitor.Core.Interfaces;

namespace SecurityMonitor.Tests.Fakes;

internal sealed class FakeFailedLoginSelfCheck : IFailedLoginSelfCheck
{
    private volatile Exception? _error;
    private int _runs;

    public int Runs => Volatile.Read(ref _runs);

    public Exception? Error
    {
        get => _error;
        set => _error = value;
    }

    public void Run()
    {
        Interlocked.Increment(ref _runs);

        if (_error is not null)
            throw _error;
    }
}
