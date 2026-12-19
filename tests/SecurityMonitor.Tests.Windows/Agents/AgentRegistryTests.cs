using SecurityMonitor.Host.Windows.Agents;
using SecurityMonitor.Tests.Windows.Fakes;

namespace SecurityMonitor.Tests.Windows.Agents;

public sealed class AgentRegistryTests
{
    private readonly AgentRegistry _registry = new();

    [Fact]
    public void Find_ForAnUnknownSession_ReturnsNull() => Assert.Null(_registry.Find(7));

    [Fact]
    public void Find_AfterAdd_ReturnsTheAgent()
    {
        var agent = new FakeAgentService();
        _registry.Add(7, agent);

        Assert.Same(agent, _registry.Find(7));
    }

    [Fact]
    public void Add_FromTheSameSession_ReplacesTheOlderAgent()
    {
        var older = new FakeAgentService();
        var newer = new FakeAgentService();

        _registry.Add(7, older);
        _registry.Add(7, newer);

        Assert.Same(newer, _registry.Find(7));
    }

    [Fact]
    public void Remove_OfAnOlderAgent_KeepsTheNewerOne()
    {
        var older = new FakeAgentService();
        var newer = new FakeAgentService();

        _registry.Add(7, older);
        _registry.Add(7, newer);
        _registry.Remove(7, older);

        Assert.Same(newer, _registry.Find(7));
    }

    [Fact]
    public void Remove_OfTheRegisteredAgent_RemovesIt()
    {
        var agent = new FakeAgentService();

        _registry.Add(7, agent);
        _registry.Remove(7, agent);

        Assert.Null(_registry.Find(7));
    }
}