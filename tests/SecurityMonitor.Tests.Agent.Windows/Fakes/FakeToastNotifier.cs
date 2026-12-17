using SecurityMonitor.Agent.Windows.Notifications;

namespace SecurityMonitor.Tests.Agent.Windows.Fakes;

internal sealed class FakeToastNotifier : IToastNotifier
{
    public List<(string Title, string Text)> Shown { get; } = [];

    public Exception? Error { get; set; }

    public void Show(string title, string text)
    {
        if (Error is not null)
            throw Error;

        Shown.Add((title, text));
    }
}
