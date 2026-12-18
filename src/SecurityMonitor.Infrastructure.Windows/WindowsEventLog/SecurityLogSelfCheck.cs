using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Infrastructure.Windows.WindowsEventLog;

public sealed class SecurityLogSelfCheck : IFailedLoginSelfCheck
{
    // A made-up wrong PIN in the shape Windows writes a 4625 entry; it describes no real PC or user.
    private const string BuiltInEntry = """<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><EventID>4625</EventID><TimeCreated SystemTime='2026-01-01T00:00:00.0000000Z'/><Computer>SELF-CHECK</Computer></System><EventData><Data Name='TargetUserName'>-</Data><Data Name='Status'>0xc000006d</Data><Data Name='SubStatus'>0xc0000380</Data><Data Name='LogonType'>2</Data><Data Name='IpAddress'>127.0.0.1</Data></EventData></Event>""";

    public void Run()
    {
        WindowsFailedLoginEvent loginEvent = FailedLoginXml.Parse(BuiltInEntry);

        if (loginEvent.LogonType != 2 || loginEvent.FailureSubStatus != 0xC0000380 || loginEvent.ComputerName != "SELF-CHECK")
            throw new InvalidDataException("The built-in failed logon was read wrongly.");
    }
}
