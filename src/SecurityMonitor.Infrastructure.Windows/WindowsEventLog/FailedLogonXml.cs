using System.Globalization;
using System.Xml.Linq;
using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Infrastructure.Windows.WindowsEventLog;

internal static class FailedLogonXml
{
    private static readonly XNamespace EventNamespace = "http://schemas.microsoft.com/win/2004/08/events/event";

    public static WindowsFailedLoginEvent Parse(string xml)
    {
        XElement root = XDocument.Parse(xml).Root ?? throw new FormatException("The event has no root element.");
        XElement system = Required(root, "System");

        var data = new Dictionary<string, string>();
        foreach (XElement element in root.Descendants(EventNamespace + "Data"))
        {
            string? name = element.Attribute("Name")?.Value;
            if (name is not null)
                data[name] = element.Value;
        }

        int.TryParse(Get(data, "LogonType"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int logonType);

        return new WindowsFailedLoginEvent
        {
            Timestamp = ParseTime(Required(system, "TimeCreated")),
            EventId = int.Parse(Required(system, "EventID").Value, CultureInfo.InvariantCulture),
            LogonType = logonType,
            UserName = Get(data, "TargetUserName"),
            Domain = Get(data, "TargetDomainName"),
            FailureStatus = ParseHex(Get(data, "Status")),
            FailureSubStatus = ParseHex(Get(data, "SubStatus")),
            SourceNetworkAddress = Get(data, "IpAddress"),
            WorkstationName = Get(data, "WorkstationName"),
            CallerProcessName = Get(data, "ProcessName"),
            ComputerName = Required(system, "Computer").Value
        };
    }

    private static XElement Required(XElement parent, string name) =>
        parent.Element(EventNamespace + name) ?? throw new FormatException($"The event has no {name} element.");

    private static DateTimeOffset ParseTime(XElement timeCreated)
    {
        string value = timeCreated.Attribute("SystemTime")?.Value ?? throw new FormatException("The event has no SystemTime.");

        return DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).ToLocalTime();
    }

    private static string? Get(Dictionary<string, string> data, string name)
    {
        if (!data.TryGetValue(name, out string? value))
            return null;

        if (string.IsNullOrWhiteSpace(value) || value == "-")
            return null;

        return value;
    }

    private static uint ParseHex(string? value)
    {
        if (value is null)
            return 0;

        string digits = value.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? value[2..] : value;

        return uint.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint result) ? result : 0;
    }
}
