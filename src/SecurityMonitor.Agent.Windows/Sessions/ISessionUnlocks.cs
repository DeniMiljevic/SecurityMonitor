namespace SecurityMonitor.Agent.Windows.Sessions;

// Tells when the user unlocks the session, so that the session watcher can be tested without locking the PC.
internal interface ISessionUnlocks
{
    event Action? Unlocked;
}
