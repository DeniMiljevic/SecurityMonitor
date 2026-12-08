using System.IO.Pipes;
using System.Security.Principal;
using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Infrastructure.Windows.Security;
using StreamJsonRpc;


namespace SecurityMonitor.Tests.Agent.Windows.Fakes;

internal sealed class FakeServicePipe : IAsyncDisposable
{
    private readonly NamedPipeServerStream _pipe;
    private readonly JsonRpc _rpc;

    private FakeServicePipe(NamedPipeServerStream pipe, JsonRpc rpc, IAgentService agent)
    {
        _pipe = pipe;
        _rpc = rpc;
        Agent = agent;
    }

    public IAgentService Agent { get; }

    public static async Task<FakeServicePipe> AcceptAsync(string pipeName, IMonitorForAgent monitor)
    {
        NamedPipeServerStream pipe = RestrictedPipe.Create(pipeName, [WindowsIdentity.GetCurrent().User!], firstInstance: false);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await pipe.WaitForConnectionAsync(timeout.Token);

        var rpc = new JsonRpc(new HeaderDelimitedMessageHandler(pipe, new SystemTextJsonFormatter()));
        rpc.AddLocalRpcTarget<IMonitorForAgent>(monitor, options: null);
        IAgentService agent = rpc.Attach<IAgentService>();
        rpc.StartListening();

        return new FakeServicePipe(pipe, rpc, agent);
    }

    public async ValueTask DisposeAsync()
    {
        _rpc.Dispose();
        await _pipe.DisposeAsync();
    }
}
