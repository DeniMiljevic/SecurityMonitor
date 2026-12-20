using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Configuration;
using SecurityMonitor.Core.Models;
using SecurityMonitor.Infrastructure.Common.Storage;
using SecurityMonitor.Tests.Fakes;

namespace SecurityMonitor.Tests.Common.Storage;

public sealed class FileMonitorStateStoreTests : IDisposable
{
    private static readonly DateTimeOffset AliveAt = new(2026, 12, 20, 0, 41, 0, TimeSpan.FromHours(1));

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"SecurityMonitor.Tests.{Guid.NewGuid():N}");
    private readonly FakeLogger<FileMonitorStateStore> _logger = new();

    private string StateFile => Path.Combine(_root, "state", "monitor-state.json");

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Load_WithoutAFile_IsEmpty() =>
        Assert.Equal(MonitorState.Empty, CreateStore().Load());

    [Fact]
    public void SaveReadPosition_IsLoadedAfterARestart()
    {
        CreateStore().SaveReadPosition("18234");

        Assert.Equal("18234", CreateStore().Load().ReadPosition);
    }

    [Fact]
    public void SaveAliveAt_IsLoadedAfterARestart()
    {
        CreateStore().SaveAliveAt(AliveAt);

        Assert.Equal(AliveAt, CreateStore().Load().AliveAt);
    }

    [Fact]
    public void Save_OneValue_KeepsTheOther()
    {
        FileMonitorStateStore store = CreateStore();

        store.SaveReadPosition("18234");
        store.SaveAliveAt(AliveAt);

        Assert.Equal(new MonitorState("18234", AliveAt), CreateStore().Load());
    }

    [Fact]
    public void Save_LeavesOnlyTheStateFile()
    {
        CreateStore().SaveReadPosition("18234");

        string file = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(StateFile)!));
        Assert.Equal(StateFile, file);
    }

    [Fact]
    public void Load_BrokenFile_IsEmptyAndWarns()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StateFile)!);
        File.WriteAllText(StateFile, "{ not json");

        Assert.Equal(MonitorState.Empty, CreateStore().Load());
        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("Could not read"));
    }

    private FileMonitorStateStore CreateStore() =>
        new(new SecurityMonitorOptions { StateFile = StateFile }, _logger);
}