using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Infrastructure.Data.Queries;

namespace SecurityMonitor.Host.Windows.Pipe;

internal sealed class MonitorForAgent : IMonitorForAgent
{
    private readonly IncidentReader _incidents;

    public MonitorForAgent(IncidentReader incidents) => _incidents = incidents;

    public Task<AwayReport> GetAwayReportAsync(DateTimeOffset since, CancellationToken ct) =>
        _incidents.GetAwayReportAsync(since, ct);
}
