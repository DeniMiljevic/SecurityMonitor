using SecurityMonitor.Agent.Windows.Sessions;

namespace SecurityMonitor.Tests.Agent.Windows.Fakes;

internal sealed class FakeSessionUnlocks : ISessionUnlocks
{
    public event Action? Unlocked;

    public bool HasListeners => Unlocked is not null;

    public void Unlock() => Unlocked?.Invoke();
}
