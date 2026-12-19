using SecurityMonitor.Agent.Windows.Notifications;
using Windows.Data.Xml.Dom;

namespace SecurityMonitor.Tests.Agent.Windows.Notifications;

public sealed class ToastNotifierTests
{
    [Fact]
    public void BuildToast_PutsTheTitleAndTheTextOnTheirLines()
    {
        XmlNodeList lines = ToastNotifier.BuildToast("While you were away", "2 failed logins").GetElementsByTagName("text");

        Assert.Equal("While you were away", lines[0].InnerText);
        Assert.Equal("2 failed logins", lines[1].InnerText);
    }

    [Fact]
    public void BuildToast_CharactersThatMeanSomethingInXml_AreEscaped()
    {
        XmlDocument toast = ToastNotifier.BuildToast("Title", "1 photo & <2> attempts");

        Assert.Contains("1 photo &amp; &lt;2", toast.GetXml());
        Assert.Equal("1 photo & <2> attempts", toast.GetElementsByTagName("text")[1].InnerText);
    }
}