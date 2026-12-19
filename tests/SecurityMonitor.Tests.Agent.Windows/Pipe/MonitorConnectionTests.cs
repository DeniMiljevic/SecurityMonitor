using SecurityMonitor.Agent.Windows.Pipe;
using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Tests.Agent.Windows.Fakes;

namespace SecurityMonitor.Tests.Agent.Windows.Pipe;

public sealed class MonitorConnectionTests
{
    [Fact]
    public void Current_BeforeAnyConnection_IsNull() =>
        Assert.Null(new MonitorConnection().Current);

    [Fact]
    public void Set_WithAMonitor_MakesItCurrent()
    {
        var connection = new MonitorConnection();
        var monitor = new FakeMonitorForAgent();

        connection.Set(monitor);

        Assert.Same(monitor, connection.Current);
    }

    [Fact]
    public void Set_WithNull_ClearsTheCurrentMonitor()
    {
        var connection = new MonitorConnection();
        connection.Set(new FakeMonitorForAgent());

        connection.Set(null);

        Assert.Null(connection.Current);
    }

    [Fact]
    public void Set_WithAMonitor_RaisesConnectedWithTheMonitorCurrent()
    {
        var connection = new MonitorConnection();
        var monitor = new FakeMonitorForAgent();
        IMonitorForAgent? currentWhenRaised = null;
        connection.Connected += () => currentWhenRaised = connection.Current;

        connection.Set(monitor);

        Assert.Same(monitor, currentWhenRaised);
    }

    [Fact]
    public void Set_WithNull_DoesNotRaiseConnected()
    {
        var connection = new MonitorConnection();
        bool raised = false;
        connection.Connected += () => raised = true;

        connection.Set(null);

        Assert.False(raised);
    }
}