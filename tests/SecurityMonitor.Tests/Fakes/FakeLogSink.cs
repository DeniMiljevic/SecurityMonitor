using Serilog.Core;
using Serilog.Events;

namespace SecurityMonitor.Tests.Fakes;

internal sealed class FakeLogSink : ILogEventSink
{
    public List<LogEvent> Events { get; } = [];

    public void Emit(LogEvent logEvent) => Events.Add(logEvent);
}
