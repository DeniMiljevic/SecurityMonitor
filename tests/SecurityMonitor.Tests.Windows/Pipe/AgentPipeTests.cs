using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Principal;
using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Host.Windows.Agents;
using SecurityMonitor.Host.Windows.Workers;
using SecurityMonitor.Tests.Windows.Fakes;
using StreamJsonRpc;

namespace SecurityMonitor.Tests.Windows.Pipe;

public sealed class AgentPipeTests
{
    private static readonly string CurrentUser = WindowsIdentity.GetCurrent().Name;
    private static readonly uint CurrentSession = (uint)Process.GetCurrentProcess().SessionId;
    private readonly string _pipeName = $"SecurityMonitor.Tests.{Guid.NewGuid():N}";
    private readonly AgentRegistry _registry = new();
    private readonly FakeAgentService _agent = new();
    private readonly FakeMonitorForAgent _monitor = new();
    private readonly FakeLogger<AgentPipeListener> _logger = new();

    [Fact]
    public async Task ConnectedAgent_IsRegisteredForItsSession()
    {
        using AgentPipeListener listener = await StartListenerAsync([CurrentUser]);
        await using FakeAgentConnection connection = await FakeAgentConnection.ConnectAsync(_pipeName, _agent);

        await WaitUntilAsync(() => _registry.Find(CurrentSession) is not null);

        await listener.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task RegisteredAgent_AnswersOverThePipe()
    {
        using AgentPipeListener listener = await StartListenerAsync([CurrentUser]);
        await using FakeAgentConnection connection = await FakeAgentConnection.ConnectAsync(_pipeName, _agent);
        await WaitUntilAsync(() => _registry.Find(CurrentSession) is not null);

        AgentPhoto photo = await _registry.Find(CurrentSession)!.CapturePhotoAsync(CancellationToken.None);

        Assert.True(photo.Succeeded);
        Assert.Equal(FakeAgentService.SmallJpeg, photo.Jpeg);

        await listener.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task ConnectedAgent_GetsTheAwayReport()
    {
        var since = new DateTimeOffset(2026, 12, 6, 17, 30, 0, TimeSpan.Zero);
        using AgentPipeListener listener = await StartListenerAsync([CurrentUser]);
        await using FakeAgentConnection connection = await FakeAgentConnection.ConnectAsync(_pipeName, _agent);

        AwayReport report = await connection.Monitor.GetAwayReportAsync(since, CancellationToken.None);

        Assert.Equal(FakeMonitorForAgent.Report, report);
        Assert.Equal(since, _monitor.LastSince);

        await listener.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task LargestAllowedPhoto_ArrivesOverThePipe()
    {
        byte[] jpeg = Jpeg(IAgentService.MaxPhotoBytes);
        _agent.Photo = AgentPhoto.Captured(jpeg);
        using AgentPipeListener listener = await StartListenerAsync([CurrentUser]);
        await using FakeAgentConnection connection = await FakeAgentConnection.ConnectAsync(_pipeName, _agent);
        await WaitUntilAsync(() => _registry.Find(CurrentSession) is not null);

        AgentPhoto photo = await _registry.Find(CurrentSession)!.CapturePhotoAsync(CancellationToken.None);

        Assert.Equal(jpeg.Length, photo.Jpeg!.Length);

        await listener.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task TooLargeMessage_DisconnectsTheAgent()
    {
        _agent.Photo = AgentPhoto.Captured(Jpeg(IAgentService.MaxPhotoBytes * 2));
        using AgentPipeListener listener = await StartListenerAsync([CurrentUser]);
        await using FakeAgentConnection connection = await FakeAgentConnection.ConnectAsync(_pipeName, _agent);
        await WaitUntilAsync(() => _registry.Find(CurrentSession) is not null);

        await Assert.ThrowsAsync<ConnectionLostException>(
            () => _registry.Find(CurrentSession)!.CapturePhotoAsync(CancellationToken.None));

        await WaitUntilAsync(() => _registry.Find(CurrentSession) is null);

        await listener.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task DisconnectedAgent_IsRemoved()
    {
        using AgentPipeListener listener = await StartListenerAsync([CurrentUser]);
        FakeAgentConnection connection = await FakeAgentConnection.ConnectAsync(_pipeName, _agent);
        await WaitUntilAsync(() => _registry.Find(CurrentSession) is not null);

        await connection.DisposeAsync();

        await WaitUntilAsync(() => _registry.Find(CurrentSession) is null);

        await listener.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task NoExistingUser_DoesNotOpenThePipe()
    {
        using AgentPipeListener listener = await StartListenerAsync(["SecurityMonitor.NoSuchUser"]);

        await listener.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task OpenedPipe_IsReported()
    {
        using AgentPipeListener listener = await StartListenerAsync([CurrentUser]);

        await WaitUntilAsync(() => _logger.Entries.Any(entry => entry.Message.Contains("is open for")));

        await listener.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task TakenPipeName_IsNotReportedAsOpen()
    {
        using var squatter = new NamedPipeServerStream(_pipeName, PipeDirection.InOut,
            NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

        using AgentPipeListener listener = await StartListenerAsync([CurrentUser]);
        await listener.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.DoesNotContain(_logger.Entries, entry => entry.Message.Contains("is open for"));
    }

    private async Task<AgentPipeListener> StartListenerAsync(string[] users)
    {
        var listener = new AgentPipeListener(_registry, _monitor, _pipeName, users, _logger);
        await listener.StartAsync(CancellationToken.None);

        return listener;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        while (!condition())
            await Task.Delay(20, timeout.Token);
    }

    private static byte[] Jpeg(int length)
    {
        var jpeg = new byte[length];
        jpeg[0] = 0xFF;
        jpeg[1] = 0xD8;
        return jpeg;
    }
}