using SecurityMonitor.Agent.Windows.Pipe;
using SecurityMonitor.Tests.Agent.Windows.Fakes;

namespace SecurityMonitor.Tests.Agent.Windows;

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
}