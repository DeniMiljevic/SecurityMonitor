using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Tests.Fakes;

internal sealed class FakeFailedLoginWatcher : IFailedLoginWatcher
{
    public event EventHandler<FailedLoginEvent>? FailedLoginDetected;
    public event EventHandler<Exception>? ProcessingFailed;
    public bool IsStarted { get; private set; }
    public bool HasListeners => FailedLoginDetected is not null || ProcessingFailed is not null;

    public void Start() => IsStarted = true;

    public void Stop() => IsStarted = false;

    public void Dispose() { }

    public void Raise(FailedLoginEvent e) => FailedLoginDetected?.Invoke(this, e);

    public void RaiseProcessingFailed(Exception error) => ProcessingFailed?.Invoke(this, error);
}
