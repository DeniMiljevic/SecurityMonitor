using SecurityMonitor.Infrastructure.Common.Logging;
using SecurityMonitor.Tests.Fakes;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace SecurityMonitor.Tests.Common.Logging;

public class SyslogPriorityEnricherTests
{
    [Theory]
    [InlineData(LogEventLevel.Fatal, "<2>")]
    [InlineData(LogEventLevel.Error, "<3>")]
    [InlineData(LogEventLevel.Warning, "<4>")]
    [InlineData(LogEventLevel.Information, "<6>")]
    [InlineData(LogEventLevel.Debug, "<7>")]
    public void Prefix_MatchesSyslogPriority(LogEventLevel level, string expected)
    {
        Assert.Equal(expected, SyslogPriorityEnricher.Prefix(level));
    }

    [Fact]
    public void WithSyslogPriority_AddsThePriorityToTheLogEvent()
    {
        var sink = new FakeLogSink();
        using Logger logger = new LoggerConfiguration()
            .Enrich.WithSyslogPriority()
            .WriteTo.Sink(sink)
            .CreateLogger();

        logger.Warning("Boot order changed");

        LogEvent logged = Assert.Single(sink.Events);
        var priority = Assert.IsType<ScalarValue>(logged.Properties[SyslogPriorityEnricher.PropertyName]);
        Assert.Equal("<4>", priority.Value);
    }
}