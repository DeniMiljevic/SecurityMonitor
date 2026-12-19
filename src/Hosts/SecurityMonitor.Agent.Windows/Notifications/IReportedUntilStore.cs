namespace SecurityMonitor.Agent.Windows.Notifications;

internal interface IReportedUntilStore
{
    DateTimeOffset? Load();

    void Save(DateTimeOffset reportedUntil);
}
