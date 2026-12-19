using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Core.Interfaces;

public interface IFailedLoginWatcher : IDisposable
{
    event EventHandler<FailedLoginEvent>? FailedLoginDetected;
    event EventHandler<Exception>? ProcessingFailed;

    void Start();

    void Stop();
}
