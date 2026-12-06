namespace SecurityMonitor.Contracts.Agent;

public sealed record AwayReport(int Incidents, int PhotosSaved, DateTimeOffset? LastUtc, string? LastMethod)
{
    public static AwayReport Empty { get; } = new(0, 0, null, null);
}
