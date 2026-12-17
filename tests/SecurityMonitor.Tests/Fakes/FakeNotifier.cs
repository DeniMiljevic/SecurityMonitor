using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Tests.Fakes;

internal sealed class FakeNotifier : INotifier
{
    private readonly Exception? _error;
    private int _warningFailuresLeft;

    private FakeNotifier(Exception? error, int warningFailures = 0)
    {
        _error = error;
        _warningFailuresLeft = warningFailures;
    }

    public List<SecurityIncident> Notified { get; } = [];
    public List<string> Warnings { get; } = [];
    public int WarningAttempts { get; private set; }

    public static FakeNotifier Working() => new(error: null);
    public static FakeNotifier ThatThrows() => new(new InvalidOperationException("Simulated notifier failure"));
    public static FakeNotifier ThatIsCanceled() => new(new OperationCanceledException());
    public static FakeNotifier FailingWarnings(int times) => new(error: null, warningFailures: times);

    public Task NotifyAsync(SecurityIncident incident, CancellationToken ct = default)
    {
        if (_error is not null)
            throw _error;

        Notified.Add(incident);
        return Task.CompletedTask;
    }

    public Task NotifyWarningAsync(string message, CancellationToken ct = default)
    {
        WarningAttempts++;

        if (_error is not null)
            throw _error;

        if (_warningFailuresLeft-- > 0)
            throw new HttpRequestException("Simulated network failure");

        Warnings.Add(message);
        return Task.CompletedTask;
    }
}