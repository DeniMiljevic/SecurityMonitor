using System.Diagnostics.CodeAnalysis;
using Microsoft.Win32;

namespace SecurityMonitor.Agent.Windows.Sessions;

// Only listens to Windows, and only while someone listens to it. Checked by hand: a toast after an unlock.
[ExcludeFromCodeCoverage]
internal sealed class SystemSessionUnlocks : ISessionUnlocks
{
    private readonly Lock _lock = new();
    private Action? _unlocked;

    public event Action? Unlocked
    {
        add
        {
            lock (_lock)
            {
                if (_unlocked is null)
                    SystemEvents.SessionSwitch += OnSessionSwitch;

                _unlocked += value;
            }
        }
        remove
        {
            lock (_lock)
            {
                _unlocked -= value;

                if (_unlocked is null)
                    SystemEvents.SessionSwitch -= OnSessionSwitch;
            }
        }
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionUnlock)
            _unlocked?.Invoke();
    }
}
