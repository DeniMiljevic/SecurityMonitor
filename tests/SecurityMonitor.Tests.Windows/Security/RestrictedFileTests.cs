using System.Security.AccessControl;
using System.Security.Principal;
using SecurityMonitor.Infrastructure.Windows.Security;

namespace SecurityMonitor.Tests.Windows.Security;

public sealed class RestrictedFileTests
{
    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier LocalSystem = new(WellKnownSidType.LocalSystemSid, null);
    private static readonly SecurityIdentifier Reader = new(WellKnownSidType.LocalServiceSid, null);

    [Fact]
    public void CreateSecurity_WithNoReaders_AllowsOnlySystemAndAdministrators() =>
        Assert.Equal(new[] { Administrators.Value, LocalSystem.Value }.Order(), Identities(RestrictedFile.CreateSecurity(readers: [])));

    [Fact]
    public void CreateSecurity_WithAReader_LetsItReadButNotWrite()
    {
        FileSecurity security = RestrictedFile.CreateSecurity(readers: [Reader]);

        FileSystemAccessRule rule = Assert.Single(Rules(security), rule => rule.IdentityReference.Value == Reader.Value);
        Assert.True(rule.FileSystemRights.HasFlag(FileSystemRights.Read));
        Assert.False(rule.FileSystemRights.HasFlag(FileSystemRights.WriteData));
    }

    [Fact]
    public void CreateSecurity_InheritsNothingFromTheFolder() =>
        Assert.True(RestrictedFile.CreateSecurity(readers: []).AreAccessRulesProtected);

    [Fact]
    public void CreateSecurity_MakesAdministratorsTheOwner() =>
        Assert.Equal(Administrators, RestrictedFile.CreateSecurity(readers: []).GetOwner(typeof(SecurityIdentifier)));

    private static IEnumerable<FileSystemAccessRule> Rules(FileSecurity security) =>
        security.GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>();

    private static string[] Identities(FileSecurity security) =>
        Rules(security).Select(rule => rule.IdentityReference.Value).Order().ToArray();
}