using System.Text.Json;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Configuration;
using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Infrastructure.Common.Storage;

public sealed class FileMonitorStateStore : IMonitorStateStore
{
    private readonly string _path;
    private readonly ILogger<FileMonitorStateStore> _logger;
    private readonly Lock _lock = new();
    private MonitorState? _state;

    public FileMonitorStateStore(SecurityMonitorOptions options, ILogger<FileMonitorStateStore> logger)
    {
        _path = Path.GetFullPath(Environment.ExpandEnvironmentVariables(options.StateFile));
        _logger = logger;
    }

    private MonitorState Current => _state ??= Read();

    public MonitorState Load()
    {
        lock (_lock)
            return Current;
    }

    public void SaveReadPosition(string position) => Update(state => state with { ReadPosition = position });

    public void SaveAliveAt(DateTimeOffset aliveAt) => Update(state => state with { AliveAt = aliveAt });

    private void Update(Func<MonitorState, MonitorState> change)
    {
        lock (_lock)
        {
            _state = change(Current);
            Write(_state);
        }
    }

    private MonitorState Read()
    {
        if (!File.Exists(_path))
            return MonitorState.Empty;

        try
        {
            return JsonSerializer.Deserialize<MonitorState>(File.ReadAllText(_path)) ?? MonitorState.Empty;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _logger.LogWarning("Could not read {Path}, so failed logins are read from now on: {Error}", _path, ex.Message);
            return MonitorState.Empty;
        }
    }

    // Writes a new file and then replaces the old one with it, so a crash while writing never leaves half a file.
    private void Write(MonitorState state)
    {
        string temporary = _path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(temporary, JsonSerializer.Serialize(state));
            File.Move(temporary, _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning("Could not save {Path}: {Error}", _path, ex.Message);
        }
    }
}
