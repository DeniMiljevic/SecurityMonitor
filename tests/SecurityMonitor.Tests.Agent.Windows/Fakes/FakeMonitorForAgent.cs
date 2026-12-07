using SecurityMonitor.Contracts.Agent;

namespace SecurityMonitor.Tests.Agent.Windows.Fakes;

internal sealed class FakeMonitorForAgent : IMonitorForAgent
{
    public Task<AwayReport> GetAwayReportAsync(DateTimeOffset since, CancellationToken ct) => Task.FromResult(AwayReport.Empty);
}
