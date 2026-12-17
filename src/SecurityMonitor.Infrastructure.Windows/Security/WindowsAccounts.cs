using System.Diagnostics.CodeAnalysis;
using System.Security.Principal;

namespace SecurityMonitor.Infrastructure.Windows.Security;

public static class WindowsAccounts
{
    public static SecurityIdentifier? TryResolve(string accountName)
    {
        if (string.IsNullOrWhiteSpace(accountName))
            return null;

        try
        {
            return (SecurityIdentifier)new NTAccount(accountName).Translate(typeof(SecurityIdentifier));
        }
        catch (IdentityNotMappedException)
        {
            return null;
        }
    }

    // Only asks Windows; the answer depends on how the tests were started.
    [ExcludeFromCodeCoverage]
    public static bool IsAdministrator()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
