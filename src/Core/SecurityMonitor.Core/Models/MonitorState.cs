namespace SecurityMonitor.Core.Models;

public sealed record MonitorState(string? ReadPosition, DateTimeOffset? AliveAt)
{
    public static MonitorState Empty { get; } = new(null, null);
}
