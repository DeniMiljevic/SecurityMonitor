using Microsoft.Extensions.Logging.Abstractions;
using SecurityMonitor.Agent.Windows.Notifications;

namespace SecurityMonitor.Tests.Agent.Windows.Notifications;

public sealed class FileReportedUntilStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"SecurityMonitor.Tests.{Guid.NewGuid():N}");

    private string StatePath => Path.Combine(_directory, "agent-state.json");

    [Fact]
    public void Load_WithNoFile_ReturnsNull() =>
        Assert.Null(CreateStore().Load());

    [Fact]
    public void Load_AfterSave_ReturnsTheSavedTime()
    {
        var reportedUntil = new DateTimeOffset(2026, 12, 8, 1, 3, 1, TimeSpan.Zero);

        CreateStore().Save(reportedUntil);

        Assert.Equal(reportedUntil, CreateStore().Load());
    }

    [Fact]
    public void Load_WithABrokenFile_ReturnsNull()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(StatePath, "not json");

        Assert.Null(CreateStore().Load());
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    private FileReportedUntilStore CreateStore() => new(StatePath, NullLogger<FileReportedUntilStore>.Instance);
}