using System.Diagnostics;
using SecurityMonitor.Api.Monitor;
using SecurityMonitor.Contracts.Monitor;

namespace SecurityMonitor.Api.Endpoints;

public static class StatusEndpoints
{
    private static readonly DateTimeOffset StartedAtUtc = Process.GetCurrentProcess().StartTime.ToUniversalTime();

    public static IEndpointRouteBuilder MapStatusEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/status", async (IMonitorService monitor, MonitorReachability reachability, CancellationToken ct) =>
            new StatusResponse(
                Service: "SecurityMonitor.Api",
                Version: typeof(StatusEndpoints).Assembly.GetName().Version?.ToString() ?? "unknown",
                StartedAtUtc: StartedAtUtc,
                Monitor: await TryGetMonitorStatusAsync(monitor, reachability, ct)));

        return app;
    }

    private static async Task<MonitorStatus?> TryGetMonitorStatusAsync(IMonitorService monitor, MonitorReachability reachability, CancellationToken ct)
    {
        try
        {
            MonitorStatus status = await monitor.GetStatusAsync(ct);
            reachability.ReportSuccess();
            return status;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            reachability.ReportFailure(ex);
            return null;
        }
    }
}

public sealed record StatusResponse(string Service, string Version, DateTimeOffset StartedAtUtc, MonitorStatus? Monitor);
