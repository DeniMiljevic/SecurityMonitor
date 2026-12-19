using SecurityMonitor.Infrastructure.Common.Hosting;

namespace SecurityMonitor.Tests.Common.Hosting;

public class ProcessingHealthTests
{
    private static readonly DateTimeOffset First = new(2026, 12, 13, 15, 7, 0, TimeSpan.Zero);

    private readonly ProcessingHealth _health = new();

    [Fact]
    public void Problem_NothingReported_IsNull() =>
        Assert.Null(_health.Problem);

    [Fact]
    public void ReportFailure_IsAProblemWithTheTypeAndTheMessage()
    {
        _health.ReportFailure(First, new FileNotFoundException("Could not load System.Xml.XDocument"));

        Assert.Equal(new ProcessingProblem(First, "FileNotFoundException: Could not load System.Xml.XDocument"), _health.Problem);
    }

    [Fact]
    public void ReportFailure_Again_KeepsTheFirstTimeAndTheLatestError()
    {
        _health.ReportFailure(First, new InvalidOperationException("First"));

        _health.ReportFailure(First.AddHours(1), new InvalidOperationException("Second"));

        Assert.Equal(new ProcessingProblem(First, "InvalidOperationException: Second"), _health.Problem);
    }

    [Fact]
    public void ReportSuccess_ClearsTheProblem()
    {
        _health.ReportFailure(First, new InvalidOperationException("Broken"));

        _health.ReportSuccess();

        Assert.Null(_health.Problem);
    }
}