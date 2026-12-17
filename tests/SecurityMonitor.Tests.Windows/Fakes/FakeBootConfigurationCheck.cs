using SecurityMonitor.Core.Interfaces;

namespace SecurityMonitor.Tests.Windows.Fakes;

internal sealed class FakeBootConfigurationCheck : IBootConfigurationCheck
{
    private readonly bool _waits;

    private FakeBootConfigurationCheck(bool waits) => _waits = waits;

    public static FakeBootConfigurationCheck Fine() => new(waits: false);

    public static FakeBootConfigurationCheck ThatWaits() => new(waits: true);

    public bool IsChecking { get; private set; }

    public string Confirms => "the fake boot configuration is fine";

    public async Task<IReadOnlyList<string>> FindProblemsAsync(CancellationToken ct = default)
    {
        IsChecking = true;

        if (_waits)
            await Task.Delay(Timeout.Infinite, ct);

        return [];
    }
}
