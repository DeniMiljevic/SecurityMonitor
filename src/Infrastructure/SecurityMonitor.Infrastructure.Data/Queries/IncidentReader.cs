using Microsoft.EntityFrameworkCore;
using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Contracts.Monitor;
using SecurityMonitor.Infrastructure.Data.Entities;

namespace SecurityMonitor.Infrastructure.Data.Queries;

public sealed class IncidentReader
{
    private readonly IDbContextFactory<SecurityMonitorDbContext> _dbFactory;

    public IncidentReader(IDbContextFactory<SecurityMonitorDbContext> dbFactory) => _dbFactory = dbFactory;

    public async Task<int> CountAsync(CancellationToken ct)
    {
        await using SecurityMonitorDbContext db = await _dbFactory.CreateDbContextAsync(ct);

        return await db.Incidents.CountAsync(ct);
    }

    public async Task<IReadOnlyList<IncidentSummary>> GetRecentAsync(int take, CancellationToken ct)
    {
        await using SecurityMonitorDbContext db = await _dbFactory.CreateDbContextAsync(ct);

        List<IncidentEntity> incidents = await db.Incidents
            .AsNoTracking()
            .OrderByDescending(incident => incident.TimestampUtc)
            .ThenByDescending(incident => incident.Id)
            .Take(Math.Clamp(take, 1, IMonitorService.MaxIncidents))
            .ToListAsync(ct);

        return incidents.Select(ToSummary).ToList();
    }

    public async Task<AwayReport> GetAwayReportAsync(DateTimeOffset since, CancellationToken ct)
    {
        await using SecurityMonitorDbContext db = await _dbFactory.CreateDbContextAsync(ct);

        DateTime sinceUtc = since.UtcDateTime;

        var incidents = await db.Incidents
            .AsNoTracking()
            .Where(incident => incident.TimestampUtc > sinceUtc)
            .OrderBy(incident => incident.TimestampUtc)
            .ThenBy(incident => incident.Id)
            .Select(incident => new { incident.TimestampUtc, incident.AuthenticationMethod, incident.CaptureSucceeded })
            .ToListAsync(ct);

        if (incidents.Count == 0)
            return AwayReport.Empty;

        var last = incidents[^1];

        return new AwayReport(
            Incidents: incidents.Count,
            PhotosSaved: incidents.Count(incident => incident.CaptureSucceeded),
            LastUtc: new DateTimeOffset(DateTime.SpecifyKind(last.TimestampUtc, DateTimeKind.Utc)),
            LastMethod: last.AuthenticationMethod);
    }

    private static IncidentSummary ToSummary(IncidentEntity incident) => new(
        incident.Id,
        new DateTimeOffset(DateTime.SpecifyKind(incident.TimestampUtc, DateTimeKind.Utc)),
        incident.AuthenticationMethod,
        incident.UserName,
        incident.LockedSessionUser,
        incident.ComputerName,
        incident.AttemptsInWindow,
        incident.CaptureSucceeded,
        incident.CaptureFailureReason);
}
