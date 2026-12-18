namespace SecurityMonitor.Infrastructure.Common.Hosting;

public sealed record ProcessingProblem(DateTimeOffset SinceUtc, string Error);
