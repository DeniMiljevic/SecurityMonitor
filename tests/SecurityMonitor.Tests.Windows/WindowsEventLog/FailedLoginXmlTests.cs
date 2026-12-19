using System.Xml;
using SecurityMonitor.Core.Models;
using SecurityMonitor.Infrastructure.Windows.WindowsEventLog;
using SecurityMonitor.Tests.Windows.TestData;

namespace SecurityMonitor.Tests.Windows.WindowsEventLog;

public sealed class FailedLoginXmlTests
{
    [Fact]
    public void Parse_WrongPinOnTheLockScreen_ReadsEveryField()
    {
        WindowsFailedLoginEvent loginEvent = FailedLoginXml.Parse(FailedLoginRecords.WrongPin);

        Assert.Equal(new DateTimeOffset(2026, 1, 10, 15, 7, 13, TimeSpan.Zero).AddTicks(3_584_169), loginEvent.Timestamp);
        Assert.Equal(4625, loginEvent.EventId);
        Assert.Equal(2, loginEvent.LogonType);
        Assert.Null(loginEvent.UserName);
        Assert.Null(loginEvent.Domain);
        Assert.Equal(0xC000006D, loginEvent.FailureStatus);
        Assert.Equal(0xC0000380, loginEvent.FailureSubStatus);
        Assert.Equal("127.0.0.1", loginEvent.SourceNetworkAddress);
        Assert.Null(loginEvent.WorkstationName);
        Assert.Equal(@"C:\Windows\System32\svchost.exe", loginEvent.CallerProcessName);
        Assert.Equal("TEST-PC", loginEvent.ComputerName);
    }

    [Fact]
    public void Parse_NetworkLogon_ReadsEveryField()
    {
        WindowsFailedLoginEvent loginEvent = FailedLoginXml.Parse(FailedLoginRecords.NetworkLogon);

        Assert.Equal(new DateTimeOffset(2026, 1, 10, 1, 25, 43, TimeSpan.Zero).AddTicks(9_753_249), loginEvent.Timestamp);
        Assert.Equal(4625, loginEvent.EventId);
        Assert.Equal(3, loginEvent.LogonType);
        Assert.Equal("nosuchuser", loginEvent.UserName);
        Assert.Null(loginEvent.Domain);
        Assert.Equal(0xC000006D, loginEvent.FailureStatus);
        Assert.Equal(0xC0000064, loginEvent.FailureSubStatus);
        Assert.Equal("::1", loginEvent.SourceNetworkAddress);
        Assert.Equal("TEST-PC", loginEvent.WorkstationName);
        Assert.Null(loginEvent.CallerProcessName);
        Assert.Equal("TEST-PC", loginEvent.ComputerName);
    }

    [Fact]
    public void Parse_Time_IsInTheLocalTimeZone()
    {
        WindowsFailedLoginEvent loginEvent = FailedLoginXml.Parse(FailedLoginRecords.WrongPin);

        Assert.Equal(TimeZoneInfo.Local.GetUtcOffset(loginEvent.Timestamp.UtcDateTime), loginEvent.Timestamp.Offset);
    }

    [Fact]
    public void Parse_StatusWithoutThePrefix_IsReadAsHex() =>
        Assert.Equal(0xC0000380, FailedLoginXml.Parse(WrongPinWith("0xc0000380", "c0000380")).FailureSubStatus);

    [Fact]
    public void Parse_StatusThatIsNotHex_IsZero() =>
        Assert.Equal(0u, FailedLoginXml.Parse(WrongPinWith("0xc0000380", "0xnothex")).FailureSubStatus);

    [Fact]
    public void Parse_EmptyValue_IsNull() =>
        Assert.Null(FailedLoginXml.Parse(WrongPinWith("<Data Name='IpAddress'>127.0.0.1</Data>", "<Data Name='IpAddress'></Data>")).SourceNetworkAddress);

    [Fact]
    public void Parse_NoLogonType_IsZero() =>
        Assert.Equal(0, FailedLoginXml.Parse(WrongPinWith("<Data Name='LogonType'>2</Data>", "")).LogonType);

    [Fact]
    public void Parse_NoTimeCreated_Throws() =>
        Assert.Throws<FormatException>(() => FailedLoginXml.Parse(WrongPinWith("<TimeCreated SystemTime='2026-01-10T15:07:13.3584169Z'/>", "")));

    [Fact]
    public void Parse_NoSystemTime_Throws() =>
        Assert.Throws<FormatException>(() => FailedLoginXml.Parse(WrongPinWith("<TimeCreated SystemTime='2026-01-10T15:07:13.3584169Z'/>", "<TimeCreated/>")));

    [Fact]
    public void Parse_NoComputer_Throws() =>
        Assert.Throws<FormatException>(() => FailedLoginXml.Parse(WrongPinWith("<Computer>TEST-PC</Computer>", "")));

    [Fact]
    public void Parse_NotXml_Throws() =>
        Assert.Throws<XmlException>(() => FailedLoginXml.Parse("not an event"));

    // Fails the test when the text to change is not in the entry, so that a typo cannot make it pass.
    private static string WrongPinWith(string original, string replacement)
    {
        Assert.Contains(original, FailedLoginRecords.WrongPin);
        return FailedLoginRecords.WrongPin.Replace(original, replacement);
    }
}