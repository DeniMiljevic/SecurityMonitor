using SecurityMonitor.Api.Monitor;
using SecurityMonitor.Contracts.Monitor;

namespace SecurityMonitor.Api.Endpoints;

public static class IncidentEndpoints
{
    private const int DefaultTake = 50;

    public static IEndpointRouteBuilder MapIncidentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/incidents", GetIncidentsAsync);

        return app;
    }

    private static async Task<IResult> GetIncidentsAsync(
        IMonitorService monitor,
        MonitorReachability reachability,
        CancellationToken ct,
        int take = DefaultTake)
    {
        if (take is < 1 or > IMonitorService.MaxIncidents)
            return Results.Problem($"'take' must be between 1 and {IMonitorService.MaxIncidents}.", statusCode: StatusCodes.Status400BadRequest);
        
        try
        {
            IReadOnlyList<IncidentSummary> incidents = await monitor.GetIncidentsAsync(take, ct);
            reachability.ReportSuccess();
            return Results.Ok(incidents);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            reachability.ReportFailure(ex);
            return Results.Problem("The monitoring service could not be reached.", statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}
