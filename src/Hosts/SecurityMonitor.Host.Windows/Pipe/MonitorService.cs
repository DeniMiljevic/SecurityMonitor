using System.Diagnostics;
using SecurityMonitor.Contracts.Monitor;
using SecurityMonitor.Infrastructure.Common.Hosting;
using SecurityMonitor.Infrastructure.Data.Queries;

namespace SecurityMonitor.Host.Windows.Pipe;

internal sealed class MonitorService : IMonitorService
{
    private static readonly DateTimeOffset StartedAtUtc = Process.GetCurrentProcess().StartTime.ToUniversalTime();
    private readonly IncidentReader _incidents;
    private readonly ProcessingHealth _health;

    public MonitorService(IncidentReader incidents, ProcessingHealth health)
    {
        _incidents = incidents;
        _health = health;
    }

    public async Task<MonitorStatus> GetStatusAsync(CancellationToken ct) => new(
        Version: typeof(MonitorService).Assembly.GetName().Version?.ToString() ?? "unknown",
        StartedAtUtc: StartedAtUtc,
        IncidentCount: await _incidents.CountAsync(ct),
        Problem: _health.Problem is { } problem ? new MonitorProblem(problem.SinceUtc, problem.Error) : null);

    public Task<IReadOnlyList<IncidentSummary>> GetIncidentsAsync(int take, CancellationToken ct) =>
        _incidents.GetRecentAsync(take, ct);
}
