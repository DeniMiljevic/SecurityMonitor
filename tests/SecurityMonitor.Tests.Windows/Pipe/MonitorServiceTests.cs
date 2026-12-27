using System.Diagnostics;
using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Contracts.Monitor;
using SecurityMonitor.Host.Windows.Pipe;
using SecurityMonitor.Infrastructure.Common.Hosting;
using SecurityMonitor.Infrastructure.Data.Entities;
using SecurityMonitor.Infrastructure.Data.Queries;
using SecurityMonitor.Tests.Windows.Fakes;

namespace SecurityMonitor.Tests.Windows.Pipe;

// The services that answer on the two pipes, over a real database.
public sealed class MonitorServiceTests : IDisposable
{
    private static readonly DateTime Older = new(2026, 12, 16, 20, 0, 0);
    private static readonly DateTime Newer = new(2026, 12, 17, 8, 30, 0);

    private readonly FakeDatabase _database = FakeDatabase.Migrated();
    private readonly ProcessingHealth _health = new();

    [Fact]
    public async Task GetStatusAsync_ReturnsTheVersionStartTimeAndIncidentCount()
    {
        await AddIncidentsAsync(Older, Newer);

        MonitorStatus status = await new MonitorService(new IncidentReader(_database), _health).GetStatusAsync(CancellationToken.None);

        Assert.Equal(typeof(MonitorService).Assembly.GetName().Version?.ToString(), status.Version);
        Assert.Equal(new DateTimeOffset(Process.GetCurrentProcess().StartTime.ToUniversalTime()), status.StartedAtUtc);
        Assert.Equal(2, status.IncidentCount);
    }

    [Fact]
    public async Task GetStatusAsync_FailedLoginsCanBeRead_HasNoProblem()
    {
        MonitorStatus status = await new MonitorService(new IncidentReader(_database), _health).GetStatusAsync(CancellationToken.None);

        Assert.Null(status.Problem);
    }

    [Fact]
    public async Task GetStatusAsync_FailedLoginsCannotBeRead_ReturnsTheProblem()
    {
        var since = new DateTimeOffset(2026, 12, 13, 15, 7, 0, TimeSpan.Zero);
        _health.ReportFailure(since, new FileNotFoundException("Could not load System.Xml.XDocument"));

        MonitorStatus status = await new MonitorService(new IncidentReader(_database), _health).GetStatusAsync(CancellationToken.None);

        Assert.Equal(new MonitorProblem(since, "FileNotFoundException: Could not load System.Xml.XDocument"), status.Problem);
    }

    [Fact]
    public async Task GetIncidentsAsync_ReturnsTheNewestUpToTake()
    {
        await AddIncidentsAsync(Older, Newer);

        IReadOnlyList<IncidentSummary> incidents = await new MonitorService(new IncidentReader(_database), _health).GetIncidentsAsync(1, CancellationToken.None);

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
                EvidenceFolder = $@"C:\evidence\{Guid.NewGuid():N}"
            });

        await db.SaveChangesAsync();
    }
}