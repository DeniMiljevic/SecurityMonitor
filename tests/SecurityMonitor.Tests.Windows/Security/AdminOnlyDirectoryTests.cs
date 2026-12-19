using System.Security.AccessControl;
using System.Security.Principal;
using SecurityMonitor.Infrastructure.Windows.Security;

namespace SecurityMonitor.Tests.Windows.Security;

public sealed class AdminOnlyDirectoryTests
{
    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier LocalSystem = new(WellKnownSidType.LocalSystemSid, null);

    private readonly DirectorySecurity _security = AdminOnlyDirectory.CreateSecurity();

    [Fact]
    public void CreateSecurity_AllowsOnlySystemAndAdministrators() =>
        Assert.Equal(new[] { Administrators.Value, LocalSystem.Value }.Order(), Identities(_security));

    [Fact]
    public void CreateSecurity_InheritsNothingFromTheParent() =>
        Assert.True(_security.AreAccessRulesProtected);

    [Fact]
    public void CreateSecurity_MakesAdministratorsTheOwner() =>
        Assert.Equal(Administrators, _security.GetOwner(typeof(SecurityIdentifier)));

    [Fact]
    public void CreateSecurity_PassesItsRulesToEverythingInside() =>
        Assert.All(Rules(_security), rule =>
            Assert.Equal(InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, rule.InheritanceFlags));

    private static IEnumerable<FileSystemAccessRule> Rules(DirectorySecurity security) =>
        security.GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>();

    private static string[] Identities(DirectorySecurity security) =>
        Rules(security).Select(rule => rule.IdentityReference.Value).Order().ToArray();
}