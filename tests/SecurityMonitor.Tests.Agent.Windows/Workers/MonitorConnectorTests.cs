using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Agent.Windows.Pipe;
using SecurityMonitor.Agent.Windows.Workers;
using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Tests.Agent.Windows.Fakes;

namespace SecurityMonitor.Tests.Agent.Windows.Workers;

public sealed class MonitorConnectorTests
{
    private readonly string _pipeName = $"SecurityMonitor.Tests.{Guid.NewGuid():N}";
    private readonly MonitorConnection _connection = new();
    private readonly FakeLogger<MonitorConnector> _logger = new();

    [Fact]
    public async Task ConnectedService_GetsAPhotoFromTheAgent()
    {
        using MonitorConnector connector = await StartConnectorAsync();
        await using FakeServicePipe service = await FakeServicePipe.AcceptAsync(_pipeName, new FakeMonitorForAgent());

        AgentPhoto photo = await service.Agent.CapturePhotoAsync(CancellationToken.None);

        Assert.Equal(FakeAgentService.SmallJpeg, photo.Jpeg);

        await connector.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task ConnectedService_CanBeAskedByOtherWorkers()
    {
        var monitor = new FakeMonitorForAgent { Report = new AwayReport(Incidents: 1, PhotosSaved: 0, LastUtc: null, LastMethod: "Pin") };
        using MonitorConnector connector = await StartConnectorAsync();
        await using FakeServicePipe service = await FakeServicePipe.AcceptAsync(_pipeName, monitor);
        await WaitUntilAsync(() => _connection.Current is not null);

        AwayReport report = await _connection.Current!.GetAwayReportAsync(DateTimeOffset.UnixEpoch, CancellationToken.None);

        Assert.Equal(monitor.Report, report);

        await connector.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task ClosedConnection_IsClearedAndMadeAgain()
    {
        using MonitorConnector connector = await StartConnectorAsync();
        FakeServicePipe first = await FakeServicePipe.AcceptAsync(_pipeName, new FakeMonitorForAgent());
        await WaitUntilAsync(() => _connection.Current is not null);

        await first.DisposeAsync();
        await WaitUntilAsync(() => _connection.Current is null);

        await using FakeServicePipe second = await FakeServicePipe.AcceptAsync(_pipeName, new FakeMonitorForAgent());
        await WaitUntilAsync(() => _connection.Current is not null);

        await connector.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task AccessDenied_SaysWhichSettingToChange()
    {
        var onlySystem = new PipeSecurity();
        onlySystem.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        await using NamedPipeServerStream pipe = NamedPipeServerStreamAcl.Create(_pipeName, PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous, inBufferSize: 0, outBufferSize: 0, onlySystem);
        using MonitorConnector connector = await StartConnectorAsync();

        await WaitUntilAsync(() => _logger.Entries.Any(entry => entry.Level == LogLevel.Error && entry.Message.Contains("Agent:Users")));

        await connector.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Stopping_WhileWaitingForTheService_EndsQuietly()
    {
        using MonitorConnector connector = await StartConnectorAsync();

        await connector.StopAsync(CancellationToken.None);

        Assert.True(connector.ExecuteTask!.IsCompleted);
        Assert.DoesNotContain(_logger.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    private async Task<MonitorConnector> StartConnectorAsync()
    {
        var connector = new MonitorConnector(new FakeAgentService(), _connection, _pipeName,
            retryDelay: TimeSpan.FromMilliseconds(50), accessDeniedRetryDelay: TimeSpan.FromMinutes(1), _logger);
        await connector.StartAsync(CancellationToken.None);

        return connector;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        while (!condition())
            await Task.Delay(20, timeout.Token);
    }
}