namespace SecurityMonitor.Host.Windows.Configuration;

internal sealed class AgentOptions
{
    public const string SectionName = "Agent";

    public List<string> Users { get; set; } = [];
}
