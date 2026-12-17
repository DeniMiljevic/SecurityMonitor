using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Tests.Fakes;

internal sealed class FakeSuccessfulLoginWatcher : ISuccessfulLoginWatcher
{
    public event EventHandler<SuccessfulLoginEvent>? SuccessfulLoginDetected;

    public bool IsStarted { get; private set; }

    public bool HasListeners => SuccessfulLoginDetected is not null;

    public void Start() => IsStarted = true;

    public void Stop() => IsStarted = false;

    public void Dispose() { }

    // Plays the part of a login session opening in the system journal.
    public void Raise(SuccessfulLoginEvent e) => SuccessfulLoginDetected?.Invoke(this, e);
}
