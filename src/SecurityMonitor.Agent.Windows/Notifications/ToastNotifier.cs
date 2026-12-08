using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace SecurityMonitor.Agent.Windows.Notifications;

internal sealed class ToastNotifier : IToastNotifier
{
    public const string AppUserModelId = "SecurityMonitor.Agent";

    public void Show(string title, string text)
    {
        var xml = new XmlDocument();
        xml.LoadXml("<toast><visual><binding template=\"ToastGeneric\"><text/><text/></binding></visual></toast>");

        XmlNodeList lines = xml.GetElementsByTagName("text");
        lines[0].AppendChild(xml.CreateTextNode(title));
        lines[1].AppendChild(xml.CreateTextNode(text));

        ToastNotificationManager.CreateToastNotifier(AppUserModelId).Show(new ToastNotification(xml));
    }
}
