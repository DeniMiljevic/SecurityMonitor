using System.Security.Principal;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Host.Windows.Configuration;
using SecurityMonitor.Host.Windows.Workers;
using SecurityMonitor.Tests.Windows.Fakes;

namespace SecurityMonitor.Tests.Windows.Workers;

public sealed class ApiTokenIssuerTests : IDisposable
{
    private static readonly WindowsIdentity CurrentUser = WindowsIdentity.GetCurrent();

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"SecurityMonitor.Tests.{Guid.NewGuid():N}");
    private readonly List<(string Path, SecurityIdentifier[] Readers)> _restricted = [];
    private readonly FakeLogger<ApiTokenIssuer> _logger = new();

    private string TokenFile => Path.Combine(_directory, "Api", "api-token");

    [Fact]
    public async Task StartAsync_NoTokenFile_CreatesARandomToken()
    {
        await CreateIssuer().StartAsync(CancellationToken.None);

        Assert.Matches("^[0-9A-F]{64}$", File.ReadAllText(TokenFile));
    }

    [Fact]
    public async Task StartAsync_TokenFileExists_KeepsTheToken()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(TokenFile)!);
        File.WriteAllText(TokenFile, "existing-token");

        await CreateIssuer().StartAsync(CancellationToken.None);

        Assert.Equal("existing-token", File.ReadAllText(TokenFile));
    }

    [Fact]
    public async Task StartAsync_TokenFileWithAnEnvironmentVariable_IsExpanded()
    {
        string relative = Path.GetRelativePath(Path.GetTempPath(), TokenFile);

        await CreateIssuer(tokenFile: Path.Combine("%TEMP%", relative)).StartAsync(CancellationToken.None);

        Assert.True(File.Exists(TokenFile));
    }

    [Fact]
    public async Task StartAsync_LetsTheServiceAccountAndTheDashboardUsersRead()
    {
        await CreateIssuer(dashboardUsers: [CurrentUser.Name]).StartAsync(CancellationToken.None);

        (string path, SecurityIdentifier[] readers) = Assert.Single(_restricted);
        Assert.Equal(TokenFile, path);
        Assert.Equal([CurrentUser.User!, CurrentUser.User!], readers);
    }

    [Fact]
    public async Task StartAsync_UnknownAccount_IsLoggedAndLeftOut()
    {
        await CreateIssuer(dashboardUsers: ["NoSuchUser-SecurityMonitorTests"]).StartAsync(CancellationToken.None);

        Assert.Equal([CurrentUser.User!], Assert.Single(_restricted).Readers);
        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("NoSuchUser-SecurityMonitorTests"));
    }

    [Fact]
    public async Task StartAsync_PermissionsCannotBeSet_LogsAnErrorAndDoesNotThrow()
    {
        var issuer = new ApiTokenIssuer(Options(TokenFile, []), (_, _) => throw new UnauthorizedAccessException("Access denied"), _logger);

        await issuer.StartAsync(CancellationToken.None);

        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task StopAsync_DoesNothing() =>
        await CreateIssuer().StopAsync(CancellationToken.None);

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    // The service account is the current user, so the test runs on any PC without administrator rights.
    private ApiTokenIssuer CreateIssuer(string? tokenFile = null, List<string>? dashboardUsers = null) =>
        new(Options(tokenFile ?? TokenFile, dashboardUsers ?? []), (path, readers) => _restricted.Add((path, readers.ToArray())), _logger);

    private static ApiTokenOptions Options(string tokenFile, List<string> dashboardUsers) => new()
    {
        TokenFile = tokenFile,
        ServiceAccount = CurrentUser.Name,
        DashboardUsers = dashboardUsers
    };
}