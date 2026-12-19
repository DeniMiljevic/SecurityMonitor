namespace SecurityMonitor.Agent.Windows.Notifications;

internal interface IToastNotifier
{
    void Show(string title, string text);
}
