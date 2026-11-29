using System.Diagnostics;
using System.Security.Principal;
using Microsoft.Extensions.Logging.Abstractions;
using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Host.Windows.Agents;
using SecurityMonitor.Host.Windows.Workers;
using SecurityMonitor.Tests.Windows.Fakes;

namespace SecurityMonitor.Tests.Windows;

public sealed class AgentPipeTests
{
    private static readonly string CurrentUser = WindowsIdentity.GetCurrent().Name;
    private static readonly uint CurrentSession = (uint)Process.GetCurrentProcess().SessionId;

    private readonly string _pipeName = $"SecurityMonitor.Tests.{Guid.NewGuid():N}";
    private readonly AgentRegistry _registry = new();
    private readonly FakeAgentService _agent = new();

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

    private async Task<AgentPipeListener> StartListenerAsync(string[] users)
    {
        var listener = new AgentPipeListener(_registry, _pipeName, users, NullLogger<AgentPipeListener>.Instance);
        await listener.StartAsync(CancellationToken.None);

        return listener;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        while (!condition())
            await Task.Delay(20, timeout.Token);
    }
}