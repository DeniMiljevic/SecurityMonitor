using SecurityMonitor.Agent.Windows.Notifications;

namespace SecurityMonitor.Tests.Agent.Windows.Fakes;

internal sealed class FakeReportedUntilStore : IReportedUntilStore
{
    public DateTimeOffset? Saved { get; set; }
    public DateTimeOffset? Load() => Saved;

    public void Save(DateTimeOffset reportedUntil) => Saved = reportedUntil;
}
