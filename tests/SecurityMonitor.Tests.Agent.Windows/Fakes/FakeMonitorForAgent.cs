using SecurityMonitor.Contracts.Agent;

namespace SecurityMonitor.Tests.Agent.Windows.Fakes;

internal sealed class FakeMonitorForAgent : IMonitorForAgent
{
    public AwayReport Report { get; set; } = AwayReport.Empty;
    public Exception? Error { get; set; }
    public List<DateTimeOffset> Requests { get; } = [];

    public Task<AwayReport> GetAwayReportAsync(DateTimeOffset since, CancellationToken ct)
    {
        Requests.Add(since);

        return Error is null ? Task.FromResult(Report) : Task.FromException<AwayReport>(Error);
    }
}
