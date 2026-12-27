using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Contracts.Monitor;
using SecurityMonitor.Infrastructure.Data.Entities;
using SecurityMonitor.Infrastructure.Data.Queries;
using SecurityMonitor.Tests.Fakes;

namespace SecurityMonitor.Tests.Data.Queries;

public class IncidentReaderTests
{
    private static readonly DateTime Older = new(2026, 10, 10, 20, 0, 0);
    private static readonly DateTime Newer = new(2026, 10, 11, 8, 30, 0);

    [Fact]
    public async Task GetRecentAsync_ReturnsTheNewestFirst()
    {
        using var database = FakeDatabase.Migrated();
        await AddIncidentsAsync(database, Older, Newer);

        IReadOnlyList<IncidentSummary> incidents = await new IncidentReader(database).GetRecentAsync(take: 10, CancellationToken.None);

        Assert.Equal([Newer, Older], incidents.Select(incident => incident.TimestampUtc.UtcDateTime));
    }

    [Fact]
    public async Task GetRecentAsync_ReturnsAtMostTake()
    {
        using var database = FakeDatabase.Migrated();
        await AddIncidentsAsync(database, Older, Newer, Newer);

        IReadOnlyList<IncidentSummary> incidents = await new IncidentReader(database).GetRecentAsync(take: 2, CancellationToken.None);

        Assert.Equal(2, incidents.Count);
    }

    [Fact]
    public async Task GetRecentAsync_ReturnsTheTimestampInUtc()
    {
        using var database = FakeDatabase.Migrated();
        await AddIncidentsAsync(database, Older);

        IncidentSummary incident = Assert.Single(await new IncidentReader(database).GetRecentAsync(take: 10, CancellationToken.None));

        Assert.Equal(TimeSpan.Zero, incident.TimestampUtc.Offset);
        Assert.Equal(new DateTimeOffset(Older, TimeSpan.Zero), incident.TimestampUtc);
    }

    [Fact]
    public async Task GetRecentAsync_ReturnsTheUserOfTheLockedSession()
    {
        using var database = FakeDatabase.Migrated();
        await using (var db = database.CreateDbContext())
        {
            db.Incidents.Add(new IncidentEntity
            {
                TimestampUtc = Older,
                AuthenticationMethod = "Pin",
                ComputerName = "PC",
                LockedSessionUser = "test-user",
                EvidenceFolder = $@"C:\evidence\{Guid.NewGuid():N}"
            });
            await db.SaveChangesAsync();
        }

        IncidentSummary incident = Assert.Single(await new IncidentReader(database).GetRecentAsync(take: 10, CancellationToken.None));

        Assert.Equal("test-user", incident.LockedSessionUser);
    }

    [Fact]
    public async Task CountAsync_CountsEveryIncident()
    {
        using var database = FakeDatabase.Migrated();
        await AddIncidentsAsync(database, Older, Newer, Newer);

        Assert.Equal(3, await new IncidentReader(database).CountAsync(CancellationToken.None));
    }

    [Fact]
    public async Task GetAwayReportAsync_WithNoIncidentsSince_ReturnsEmpty()
    {
        using var database = FakeDatabase.Migrated();
        await AddIncidentsAsync(database, Older);

        AwayReport report = await new IncidentReader(database).GetAwayReportAsync(Utc(Newer), CancellationToken.None);

        Assert.Equal(AwayReport.Empty, report);
    }

    [Fact]
    public async Task GetAwayReportAsync_CountsOnlyIncidentsAfterSince()
    {
        using var database = FakeDatabase.Migrated();
        await AddIncidentsAsync(database, Older, Newer, Newer);

        AwayReport report = await new IncidentReader(database).GetAwayReportAsync(Utc(Older), CancellationToken.None);

        Assert.Equal(2, report.Incidents);
    }

    [Fact]
    public async Task GetAwayReportAsync_ReturnsTheLastIncident()
    {
        using var database = FakeDatabase.Migrated();
        await AddIncidentAsync(database, Newer, method: "Password", captured: false);
        await AddIncidentAsync(database, Older, method: "Pin", captured: false);

        AwayReport report = await new IncidentReader(database).GetAwayReportAsync(Utc(Older.AddHours(-1)), CancellationToken.None);

        Assert.Equal(Utc(Newer), report.LastUtc);
        Assert.Equal("Password", report.LastMethod);
    }

    [Fact]
    public async Task GetAwayReportAsync_CountsTheSavedPhotos()
    {
        using var database = FakeDatabase.Migrated();
        await AddIncidentAsync(database, Newer, method: "Pin", captured: true);
        await AddIncidentAsync(database, Newer, method: "Pin", captured: false);
        await AddIncidentAsync(database, Newer, method: "Pin", captured: true);

        AwayReport report = await new IncidentReader(database).GetAwayReportAsync(Utc(Older), CancellationToken.None);

        Assert.Equal(2, report.PhotosSaved);
    }

    private static async Task AddIncidentsAsync(FakeDatabase database, params DateTime[] timestampsUtc)
    {
        await using var db = database.CreateDbContext();

        foreach (DateTime timestamp in timestampsUtc)
            db.Incidents.Add(new IncidentEntity
            {
                TimestampUtc = timestamp,
                AuthenticationMethod = "Pin",
                ComputerName = "PC",
                EvidenceFolder = $@"C:\evidence\{Guid.NewGuid():N}"
            });

        await db.SaveChangesAsync();
    }

    private static async Task AddIncidentAsync(FakeDatabase database, DateTime timestampUtc, string method, bool captured)
    {
        await using var db = database.CreateDbContext();

        db.Incidents.Add(new IncidentEntity
        {
            TimestampUtc = timestampUtc,
            AuthenticationMethod = method,
            ComputerName = "PC",
            CaptureSucceeded = captured,
            EvidenceFolder = $@"C:\evidence\{Guid.NewGuid():N}"
        });

        await db.SaveChangesAsync();
    }

    private static DateTimeOffset Utc(DateTime timestamp) => new(timestamp, TimeSpan.Zero);
}