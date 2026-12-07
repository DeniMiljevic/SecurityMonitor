using SecurityMonitor.Agent.Windows.Notifications;

namespace SecurityMonitor.Tests.Agent.Windows.Fakes;

internal sealed class FakeToastNotifier : IToastNotifier
{
    public List<(string Title, string Text)> Shown { get; } = [];

    public void Show(string title, string text) => Shown.Add((title, text));
}
