using System.IO.Pipes;
using Microsoft.Extensions.Configuration;
using SecurityMonitor.Api.Monitor;
using SecurityMonitor.Contracts.Monitor;
using SecurityMonitor.Tests.Api.Fakes;
using StreamJsonRpc;

namespace SecurityMonitor.Tests.Api.Monitor;

public sealed class MonitorClientTests
{
    private readonly string _pipeName = $"SecurityMonitor.Tests.{Guid.NewGuid():N}";
    private readonly FakeMonitorService _monitor = new();

    [Fact]
    public async Task GetStatusAsync_ReturnsTheStatusFromThePipe()
    {
        _monitor.Status = new MonitorStatus(
            "2.0.0.0",
            new DateTimeOffset(2026, 12, 17, 14, 0, 0, TimeSpan.Zero),
            IncidentCount: 3,
            Problem: new MonitorProblem(new DateTimeOffset(2026, 12, 13, 15, 7, 0, TimeSpan.Zero), "FileNotFoundException: Could not load System.Xml.XDocument"));

        MonitorStatus status = await ServeOnceAsync(client => client.GetStatusAsync(CancellationToken.None));

        Assert.Equal(_monitor.Status, status);
    }

    [Fact]
    public async Task GetIncidentsAsync_PassesTakeAndReturnsTheIncidents()
    {
        var incident = new IncidentSummary(1, new DateTimeOffset(2026, 12, 17, 14, 0, 0, TimeSpan.Zero), "Pin", null, "test-user", "TEST-PC", 1, true, null);
        _monitor.Incidents.Add(incident);

        IReadOnlyList<IncidentSummary> incidents = await ServeOnceAsync(client => client.GetIncidentsAsync(5, CancellationToken.None));

        Assert.Equal(5, _monitor.RequestedTake);
        Assert.Equal(incident, Assert.Single(incidents));
    }

    [Fact]
    public async Task GetStatusAsync_NoMonitor_TimesOut() =>
        await Assert.ThrowsAsync<TimeoutException>(() => CreateClient().GetStatusAsync(CancellationToken.None));

    private async Task<T> ServeOnceAsync<T>(Func<MonitorClient, Task<T>> call)
    {
        await using var server = new NamedPipeServerStream(_pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

        Task<T> result = call(CreateClient());
        await server.WaitForConnectionAsync();

        using var rpc = new JsonRpc(new HeaderDelimitedMessageHandler(server, new SystemTextJsonFormatter()), _monitor);
        rpc.StartListening();

        return await result.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private MonitorClient CreateClient() =>
        new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Monitor:PipeName"] = _pipeName }).Build());
}