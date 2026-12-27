using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Configuration;
using SecurityMonitor.Infrastructure.Data;
using SecurityMonitor.Infrastructure.Data.Entities;
using SecurityMonitor.Infrastructure.Data.Import;
using SecurityMonitor.Tests.Fakes;
using SecurityMonitor.Tests.TestData;

namespace SecurityMonitor.Tests.Data.Import;

public sealed class EvidenceImporterTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"SecurityMonitor.Tests.{Guid.NewGuid():N}");
    private readonly FakeLogger<EvidenceImporter> _logger = new();
    private readonly FakeDatabase _database = FakeDatabase.Migrated();

    public void Dispose()
    {
        _database.Dispose();
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task ImportMissingAsync_FolderWithoutARow_AddsTheRow()
    {
        string folder = EvidenceJson.Write(Path.Combine(_root, "2026-12-24", "19-25-36"), lockedSessionUser: "test-user");

        await CreateImporter(_database).ImportMissingAsync(CancellationToken.None);

        IncidentEntity row = Assert.Single(await RowsAsync());
        Assert.Equal(folder, row.EvidenceFolder);
        Assert.Equal("test-user", row.LockedSessionUser);
    }

    [Fact]
    public async Task ImportMissingAsync_FolderAlreadyHasARow_DoesNotAddAnother()
    {
        EvidenceJson.Write(Path.Combine(_root, "2026-12-24", "19-25-36"), lockedSessionUser: null);
        await CreateImporter(_database).ImportMissingAsync(CancellationToken.None);

        await CreateImporter(_database).ImportMissingAsync(CancellationToken.None);

        Assert.Single(await RowsAsync());
    }

    [Fact]
    public async Task ImportMissingAsync_RowWithoutTheUserOfTheLockedSession_TakesItFromTheFile()
    {
        string folder = EvidenceJson.Write(Path.Combine(_root, "2026-12-24", "19-25-36"), lockedSessionUser: "test-user");
        await AddRowAsync(folder);

        await CreateImporter(_database).ImportMissingAsync(CancellationToken.None);

        IncidentEntity row = Assert.Single(await RowsAsync());
        Assert.Equal("test-user", row.LockedSessionUser);
    }

    [Fact]
    public async Task ImportMissingAsync_FileIsNotAnIncident_SkipsItAndAddsTheRest()
    {
        string broken = Path.Combine(_root, "2026-12-24", "19-25-36");
        Directory.CreateDirectory(broken);
        await File.WriteAllTextAsync(Path.Combine(broken, "event.json"), "{ \"timestamp\": ");
        string folder = EvidenceJson.Write(Path.Combine(_root, "2026-12-24", "19-30-00"), lockedSessionUser: null);

        await CreateImporter(_database).ImportMissingAsync(CancellationToken.None);

        Assert.Equal(folder, Assert.Single(await RowsAsync()).EvidenceFolder);
        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains(broken));
    }

    [Fact]
    public async Task ImportMissingAsync_EvidenceFolderDoesNotExist_DoesNothing()
    {
        await CreateImporter(_database).ImportMissingAsync(CancellationToken.None);

        Assert.Empty(await RowsAsync());
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task ImportMissingAsync_DatabaseCannotBeOpened_LogsAnErrorAndDoesNotThrow()
    {
        EvidenceJson.Write(Path.Combine(_root, "2026-12-24", "19-25-36"), lockedSessionUser: null);
        using var database = FakeDatabase.ThatThrows();

        await CreateImporter(database).ImportMissingAsync(CancellationToken.None);

        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Error);
    }

    private EvidenceImporter CreateImporter(FakeDatabase database) =>
        new(database, new SecurityMonitorOptions { EvidenceDirectory = _root }, _logger);

    private async Task<List<IncidentEntity>> RowsAsync()
    {
        await using SecurityMonitorDbContext db = _database.CreateDbContext();
        return await db.Incidents.ToListAsync();
    }

    private async Task AddRowAsync(string folder)
    {
        await using SecurityMonitorDbContext db = _database.CreateDbContext();
        db.Incidents.Add(new IncidentEntity { AuthenticationMethod = "Pin", ComputerName = "TEST-PC", EvidenceFolder = folder });
        await db.SaveChangesAsync();
    }
}