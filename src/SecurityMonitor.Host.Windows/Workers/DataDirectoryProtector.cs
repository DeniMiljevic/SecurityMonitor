using System.Security.Principal;
using SecurityMonitor.Core.Configuration;
using SecurityMonitor.Infrastructure.Windows.Security;

namespace SecurityMonitor.Host.Windows.Workers;

public sealed class DataDirectoryProtector : IHostedService
{
    private readonly SecurityMonitorOptions _options;
    private readonly string _dataDirectory;
    private readonly string _secretsFile;
    private readonly Action<string> _protectDirectory;
    private readonly Action<string, IEnumerable<SecurityIdentifier>> _restrictFile;
    private readonly ILogger<DataDirectoryProtector> _logger;

    public DataDirectoryProtector(SecurityMonitorOptions options, ILogger<DataDirectoryProtector> logger)
        : this(options, WindowsPaths.DataDirectory, WindowsPaths.SecretsFile, AdminOnlyDirectory.Apply, RestrictedFile.Apply, logger)
    {
    }

    // Lets a test use its own folder and check the permissions without administrator rights.
    internal DataDirectoryProtector(
        SecurityMonitorOptions options,
        string dataDirectory,
        string secretsFile,
        Action<string> protectDirectory,
        Action<string, IEnumerable<SecurityIdentifier>> restrictFile,
        ILogger<DataDirectoryProtector> logger)
    {
        _options = options;
        _dataDirectory = dataDirectory;
        _secretsFile = secretsFile;
        _protectDirectory = protectDirectory;
        _restrictFile = restrictFile;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken ct)
    {
        string evidence = Path.GetFullPath(Environment.ExpandEnvironmentVariables(_options.EvidenceDirectory));

        foreach (string directory in new[] { _dataDirectory, evidence }.Distinct(StringComparer.OrdinalIgnoreCase))
            Protect(directory);

        ProtectSecrets();

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;

    private void Protect(string directory)
    {
        try
        {
            _protectDirectory(directory);
            _logger.LogInformation("Access to {Directory} is limited to administrators", directory);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Could not limit access to {Directory} to administrators: {Error} Run the app as administrator", directory, ex.Message);
        }
    }

    private void ProtectSecrets()
    {
        if (!File.Exists(_secretsFile))
            return;

        try
        {
            _restrictFile(_secretsFile, []);
            _logger.LogInformation("Access to {File} is limited to administrators", _secretsFile);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Could not limit access to {File} to administrators: {Error} Run the app as administrator", _secretsFile, ex.Message);
        }
    }
}