using System.Text.Json;

namespace SecurityMonitor.Agent.Windows.Notifications;

internal sealed class FileReportedUntilStore : IReportedUntilStore
{
    private const string DefaultPath = @"%LocalAppData%\SecurityMonitor\Agent\agent-state.json";

    private readonly string _path;
    private readonly ILogger<FileReportedUntilStore> _logger;

    public FileReportedUntilStore(IConfiguration config, ILogger<FileReportedUntilStore> logger)
        : this(Environment.ExpandEnvironmentVariables(config["Agent:StatePath"] ?? DefaultPath), logger) { }

    internal FileReportedUntilStore(string path, ILogger<FileReportedUntilStore> logger)
    {
        _path = path;
        _logger = logger;
    }

    public DateTimeOffset? Load()
    {
        if (!File.Exists(_path))
            return null;

        try
        {
            return JsonSerializer.Deserialize<AgentState>(File.ReadAllText(_path))?.ReportedUntil;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _logger.LogWarning("Could not read {Path}, so incidents are reported since the agent started: {Error}", _path, ex.Message);
            return null;
        }
    }

    public void Save(DateTimeOffset reportedUntil)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(new AgentState(reportedUntil)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning("Could not save {Path}, so a restarted agent may report incidents again: {Error}", _path, ex.Message);
        }
    }

    private sealed record AgentState(DateTimeOffset ReportedUntil);
}
