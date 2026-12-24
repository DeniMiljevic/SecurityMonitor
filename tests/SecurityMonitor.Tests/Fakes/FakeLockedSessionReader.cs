using SecurityMonitor.Core.Interfaces;

namespace SecurityMonitor.Tests.Fakes;

internal sealed class FakeLockedSessionReader : ILockedSessionReader
{
    private readonly Func<string?> _read;

    private FakeLockedSessionReader(Func<string?> read) => _read = read;

    public int CallCount { get; private set; }

    public static FakeLockedSessionReader Nobody() => new(() => null);
    public static FakeLockedSessionReader With(string user) => new(() => user);
    public static FakeLockedSessionReader ThatThrows() => new(() => throw new InvalidOperationException("Windows did not answer"));

    public string? LockedSessionUser()
    {
        CallCount++;
        return _read();
    }
}
