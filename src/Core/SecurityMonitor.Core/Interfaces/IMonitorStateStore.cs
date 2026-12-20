using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Core.Interfaces;

public interface IMonitorStateStore
{
    MonitorState Load();

    void SaveReadPosition(string position);

    void SaveAliveAt(DateTimeOffset aliveAt);
}
