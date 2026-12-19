using System.Security.Principal;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Configuration;
using SecurityMonitor.Host.Windows.Workers;
using SecurityMonitor.Tests.Windows.Fakes;

namespace SecurityMonitor.Tests.Windows.Workers;

public sealed class DataDirectoryProtectorTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"SecurityMonitor.Tests.{Guid.NewGuid():N}");
    private readonly List<string> _protectedDirectories = [];
    private readonly List<(string Path, SecurityIdentifier[] Readers)> _restrictedFiles = [];
    private readonly FakeLogger<DataDirectoryProtector> _logger = new();

    private string DataDirectory => Path.Combine(_directory, "Data");
    private string Evidence => Path.Combine(_directory, "Evidence");
    private string SecretsFile => Path.Combine(DataDirectory, "secrets.json");

    [Fact]
    public async Task StartAsync_ProtectsTheDataDirectoryAndTheEvidence()
    {
        await CreateProtector(Evidence).StartAsync(CancellationToken.None);

        Assert.Equal([DataDirectory, Evidence], _protectedDirectories);
    }

    [Fact]
    public async Task StartAsync_EvidenceIsTheDataDirectory_ProtectsItOnce()
    {
        await CreateProtector(DataDirectory.ToUpperInvariant()).StartAsync(CancellationToken.None);

        Assert.Equal([DataDirectory], _protectedDirectories);
    }

    [Fact]
    public async Task StartAsync_EvidenceWithAnEnvironmentVariable_IsExpanded()
    {
        string relative = Path.GetRelativePath(Path.GetTempPath(), Evidence);

        await CreateProtector(Path.Combine("%TEMP%", relative)).StartAsync(CancellationToken.None);

        Assert.Equal(Path.GetFullPath(Path.Combine(Environment.ExpandEnvironmentVariables("%TEMP%"), relative)), _protectedDirectories[1]);
    }

    [Fact]
    public async Task StartAsync_SecretsFileExists_IsLimitedToAdministrators()
    {
        Directory.CreateDirectory(DataDirectory);
        File.WriteAllText(SecretsFile, "{}");

        await CreateProtector(Evidence).StartAsync(CancellationToken.None);

        (string path, SecurityIdentifier[] readers) = Assert.Single(_restrictedFiles);
        Assert.Equal(SecretsFile, path);
        Assert.Empty(readers);
    }

    [Fact]
    public async Task StartAsync_NoSecretsFile_IsLeftAlone()
    {
        await CreateProtector(Evidence).StartAsync(CancellationToken.None);

        Assert.Empty(_restrictedFiles);
    }

    [Fact]
    public async Task StartAsync_DirectoryCannotBeProtected_LogsAWarningAndGoesOn()
    {
        var protector = new DataDirectoryProtector(
            new SecurityMonitorOptions { EvidenceDirectory = Evidence },
            DataDirectory,
            SecretsFile,
            directory => throw new UnauthorizedAccessException("Access denied"),
            (path, readers) => _restrictedFiles.Add((path, readers.ToArray())),
            _logger);

        await protector.StartAsync(CancellationToken.None);

        Assert.Equal(2, _logger.Entries.Count(entry => entry.Level == LogLevel.Warning && entry.Message.Contains("Access denied")));
    }

    [Fact]
    public async Task StartAsync_SecretsCannotBeLimited_LogsAWarning()
    {
        Directory.CreateDirectory(DataDirectory);
        File.WriteAllText(SecretsFile, "{}");
        var protector = new DataDirectoryProtector(
            new SecurityMonitorOptions { EvidenceDirectory = Evidence },
            DataDirectory,
            SecretsFile,
            _protectedDirectories.Add,
            (_, _) => throw new UnauthorizedAccessException("Access denied"),
            _logger);

        await protector.StartAsync(CancellationToken.None);

        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains(SecretsFile));
    }

    [Fact]
    public async Task StopAsync_DoesNothing() =>
        await CreateProtector(Evidence).StopAsync(CancellationToken.None);

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    private DataDirectoryProtector CreateProtector(string evidenceDirectory) => new(
        new SecurityMonitorOptions { EvidenceDirectory = evidenceDirectory },
        DataDirectory,
        SecretsFile,
        _protectedDirectories.Add,
        (path, readers) => _restrictedFiles.Add((path, readers.ToArray())),
        _logger);
}