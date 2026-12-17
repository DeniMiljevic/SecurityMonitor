using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace SecurityMonitor.Tests.Fakes;

// A queue, not a list: the code under test may log from another thread while the test reads.
internal sealed class FakeLogger<T> : ILogger<T>
{
    public ConcurrentQueue<(LogLevel Level, string Message)> Entries { get; } = new();
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Entries.Enqueue((logLevel, formatter(state, exception)));
}