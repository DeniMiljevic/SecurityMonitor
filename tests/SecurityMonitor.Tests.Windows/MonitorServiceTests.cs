using System.Diagnostics;
using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Contracts.Monitor;
using SecurityMonitor.Host.Windows.Pipe;
using SecurityMonitor.Infrastructure.Data.Entities;
using SecurityMonitor.Infrastructure.Data.Queries;
using SecurityMonitor.Tests.Windows.Fakes;

namespace SecurityMonitor.Tests.Windows;

// The services that answer on the two pipes, over a real database.
public sealed class MonitorServiceTests : IDisposable
{
    private static readonly DateTime Older = new(2026, 12, 16, 20, 0, 0);
    private static readonly DateTime Newer = new(2026, 12, 17, 8, 30, 0);

    private readonly FakeDatabase _database = FakeDatabase.Migrated();

    [Fact]
    public async Task GetStatusAsync_ReturnsTheVersionStartTimeAndIncidentCount()
    {
        await AddIncidentsAsync(Older, Newer);

        MonitorStatus status = await new MonitorService(new IncidentReader(_database)).GetStatusAsync(CancellationToken.None);

        Assert.Equal(typeof(MonitorService).Assembly.GetName().Version?.ToString(), status.Version);
        Assert.Equal(new DateTimeOffset(Process.GetCurrentProcess().StartTime.ToUniversalTime()), status.StartedAtUtc);
        Assert.Equal(2, status.IncidentCount);
    }

    [Fact]
    public async Task GetIncidentsAsync_ReturnsTheNewestUpToTake()
    {
        await AddIncidentsAsync(Older, Newer);

        IReadOnlyList<IncidentSummary> incidents = await new MonitorService(new IncidentReader(_database)).GetIncidentsAsync(1, CancellationToken.None);

        Assert.Equal(new DateTimeOffset(Newer, TimeSpan.Zero), Assert.Single(incidents).TimestampUtc);
    }

    [Fact]
    public async Task GetAwayReportAsync_CountsOnlyTheIncidentsSince()
    {
        await AddIncidentsAsync(Older, Newer);

        AwayReport report = await new MonitorForAgent(new IncidentReader(_database))
            .GetAwayReportAsync(new DateTimeOffset(Older, TimeSpan.Zero), CancellationToken.None);

        Assert.Equal(new AwayReport(1, 0, new DateTimeOffset(Newer, TimeSpan.Zero), "Pin"), report);
    }

    public void Dispose() => _database.Dispose();

    private async Task AddIncidentsAsync(params DateTime[] timestampsUtc)
    {
        await using var db = _database.CreateDbContext();

        foreach (DateTime timestamp in timestampsUtc)
            db.Incidents.Add(new IncidentEntity
            {
                TimestampUtc = timestamp,
                AuthenticationMethod = "Pin",
                ComputerName = "TEST-PC",
                EvidenceFolder = @"C:\evidence"
            });

        await db.SaveChangesAsync();
    }
}