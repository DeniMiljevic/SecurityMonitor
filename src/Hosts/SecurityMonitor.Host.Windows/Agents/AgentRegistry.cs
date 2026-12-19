using System.Collections.Concurrent;
using SecurityMonitor.Contracts.Agent;

namespace SecurityMonitor.Host.Windows.Agents;

internal sealed class AgentRegistry
{
    private readonly ConcurrentDictionary<uint, IAgentService> _agents = new();

    public void Add(uint sessionId, IAgentService agent) => _agents[sessionId] = agent;

    public void Remove(uint sessionId, IAgentService agent) => _agents.TryRemove(new KeyValuePair<uint, IAgentService>(sessionId, agent));

    public IAgentService? Find(uint sessionId) => _agents.TryGetValue(sessionId, out IAgentService? agent) ? agent : null;
}
