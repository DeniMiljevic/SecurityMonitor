using System.Diagnostics.CodeAnalysis;
using System.Security.AccessControl;
using System.Security.Principal;

namespace SecurityMonitor.Infrastructure.Windows.Security;

public static class AdminOnlyDirectory
{
    // Only applies the permissions, which needs administrator rights; what they are is tested in CreateSecurity.
    [ExcludeFromCodeCoverage]
    public static void Apply(string path)
    {
        DirectorySecurity security = CreateSecurity();

        var directory = new DirectoryInfo(path);
        if (directory.Exists)
            directory.SetAccessControl(security);
        else
            directory.Create(security);
    }

    // Separate from Apply, so a test can check the rules without administrator rights.
    internal static DirectorySecurity CreateSecurity()
    {
        var administrators = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);

        var security = new DirectorySecurity();
        security.SetOwner(administrators);
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(FullControl(system));
        security.AddAccessRule(FullControl(administrators));

        return security;
    }

    private static FileSystemAccessRule FullControl(SecurityIdentifier identity) =>
        new(identity, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow);
}
