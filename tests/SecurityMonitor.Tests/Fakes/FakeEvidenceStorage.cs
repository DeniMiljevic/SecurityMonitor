using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Tests.Fakes;

internal sealed class FakeEvidenceStorage : IEvidenceStorage
{
    private readonly Exception? _error;
    private FakeEvidenceStorage(Exception? error) => _error = error;
    public List<SecurityIncident> Saved { get; } = [];

    public static FakeEvidenceStorage Working() => new(error: null);
    public static FakeEvidenceStorage ThatThrows() => new(new IOException("Simulated disk full"));
    public static FakeEvidenceStorage ThatIsCanceled() => new(new OperationCanceledException());

    public Task<string> SaveAsync(SecurityIncident incident, CancellationToken ct = default)
    {
        if (_error is not null)
            throw _error;

        Saved.Add(incident);
        return Task.FromResult(@"C:\fake\evidence");
    }
}
