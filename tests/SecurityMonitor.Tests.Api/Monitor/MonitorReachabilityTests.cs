using Microsoft.Extensions.Logging;
using SecurityMonitor.Api.Monitor;
using SecurityMonitor.Tests.Api.Fakes;

namespace SecurityMonitor.Tests.Api.Monitor;

public sealed class MonitorReachabilityTests
{
    private readonly FakeLogger<MonitorReachability> _logger = new();
    private readonly MonitorReachability _reachability;

    public MonitorReachabilityTests() => _reachability = new MonitorReachability(_logger);

    [Fact]
    public void ReportFailure_ForTheFirstTime_LogsAWarning()
    {
        _reachability.ReportFailure(new TimeoutException());

        Assert.Equal([LogLevel.Warning], Levels());
    }

    [Fact]
    public void ReportFailure_WhileStillUnreachable_LogsOnlyDebug()
    {
        _reachability.ReportFailure(new TimeoutException());
        _reachability.ReportFailure(new TimeoutException());
        _reachability.ReportFailure(new TimeoutException());

        Assert.Equal([LogLevel.Warning, LogLevel.Debug, LogLevel.Debug], Levels());
    }

    [Fact]
    public void ReportSuccess_AfterAFailure_LogsThatItIsReachableAgain()
    {
        _reachability.ReportFailure(new TimeoutException());

        _reachability.ReportSuccess();

        Assert.Equal([LogLevel.Warning, LogLevel.Information], Levels());
    }

    [Fact]
    public void ReportSuccess_WhenAlwaysReachable_LogsNothing()
    {
        _reachability.ReportSuccess();
        _reachability.ReportSuccess();

        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public void ReportFailure_AfterTheServiceCameBack_LogsAWarningAgain()
    {
        _reachability.ReportFailure(new TimeoutException());
        _reachability.ReportSuccess();

        _reachability.ReportFailure(new TimeoutException());

        Assert.Equal([LogLevel.Warning, LogLevel.Information, LogLevel.Warning], Levels());
    }

    private LogLevel[] Levels() => _logger.Entries.Select(entry => entry.Level).ToArray();
}