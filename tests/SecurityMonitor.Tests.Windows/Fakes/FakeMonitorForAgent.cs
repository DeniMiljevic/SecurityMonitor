using SecurityMonitor.Contracts.Agent;

namespace SecurityMonitor.Tests.Windows.Fakes;

internal sealed class FakeMonitorForAgent : IMonitorForAgent
{
    public static readonly AwayReport Report = new(
        Incidents: 2,
        PhotosSaved: 1,
        LastUtc: new DateTimeOffset(2026, 12, 6, 18, 0, 0, TimeSpan.Zero),
        LastMethod: "Pin");

    public DateTimeOffset? LastSince { get; private set; }

    public Task<AwayReport> GetAwayReportAsync(DateTimeOffset since, CancellationToken ct)
    {
        LastSince = since;
        return Task.FromResult(Report);
    }
}
