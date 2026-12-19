namespace SecurityMonitor.Contracts.Agent;

public interface IMonitorForAgent
{
    Task<AwayReport> GetAwayReportAsync(DateTimeOffset since, CancellationToken ct);
}
