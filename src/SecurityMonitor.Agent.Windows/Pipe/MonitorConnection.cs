using SecurityMonitor.Contracts.Agent;
using Windows.ApplicationModel.Contacts;

namespace SecurityMonitor.Agent.Windows.Pipe;

internal sealed class MonitorConnection
{
    private IMonitorForAgent? _current;
    public event Action? Connected;

    public IMonitorForAgent? Current => Volatile.Read(ref _current);

    public void Set(IMonitorForAgent? monitor)
    {
        Volatile.Write(ref _current, monitor);

        if (monitor is not null)
            Connected?.Invoke();
    }
}
