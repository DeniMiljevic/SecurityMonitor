namespace SecurityMonitor.Core.Interfaces;

public interface IBootConfigurationCheck
{
    string Confirms { get; }

    Task<IReadOnlyList<string>> FindProblemsAsync(CancellationToken ct = default);
}
