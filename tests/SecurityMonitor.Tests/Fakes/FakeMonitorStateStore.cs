using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Tests.Fakes;

internal sealed class FakeMonitorStateStore : IMonitorStateStore
{
    public MonitorState State { get; set; } = MonitorState.Empty;

    public MonitorState Load() => State;

    public void SaveReadPosition(string position) => State = State with { ReadPosition = position };

    public void SaveAliveAt(DateTimeOffset aliveAt) => State = State with { AliveAt = aliveAt };
}
