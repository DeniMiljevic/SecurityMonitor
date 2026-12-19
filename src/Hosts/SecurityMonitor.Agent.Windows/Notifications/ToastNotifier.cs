using System.Diagnostics.CodeAnalysis;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace SecurityMonitor.Agent.Windows.Notifications;

internal sealed class ToastNotifier : IToastNotifier
{
    public const string AppUserModelId = "SecurityMonitor.Agent";

    // Only hands the toast to Windows; what it shows is tested in BuildToast, the toast itself by hand after an unlock.
    [ExcludeFromCodeCoverage]
    public void Show(string title, string text) =>
        ToastNotificationManager.CreateToastNotifier(AppUserModelId).Show(new ToastNotification(BuildToast(title, text)));

    // Text nodes instead of building the XML as a string, so that a < or & in the text cannot break it.
    internal static XmlDocument BuildToast(string title, string text)
    {
        var xml = new XmlDocument();
        xml.LoadXml("<toast><visual><binding template=\"ToastGeneric\"><text/><text/></binding></visual></toast>");

        XmlNodeList lines = xml.GetElementsByTagName("text");
        lines[0].AppendChild(xml.CreateTextNode(title));
        lines[1].AppendChild(xml.CreateTextNode(text));

        return xml;
    }
}
