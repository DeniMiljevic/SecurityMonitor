using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Infrastructure.Linux.Journal;

public sealed class JournalSelfCheck : IFailedLoginSelfCheck
{
    // A made-up failed login in the shape journalctl prints it; it describes no real PC or user.
    private const string BuiltInEntry = """{"__REALTIME_TIMESTAMP":"1767225600000000","_HOSTNAME":"self-check","MESSAGE":"pam_unix(lightdm:auth): authentication failure; logname= uid=0 euid=0 tty=:0 ruser= rhost=  user=self-check"}""";

    public void Run()
    {
        LinuxFailedLoginEvent? loginEvent = JournalEntryParser.TryParse(BuiltInEntry);

        if (loginEvent is null || loginEvent.Service != "lightdm" || loginEvent.UserName != "self-check")
            throw new InvalidDataException("The built-in failed login was read wrongly.");
    }
}
