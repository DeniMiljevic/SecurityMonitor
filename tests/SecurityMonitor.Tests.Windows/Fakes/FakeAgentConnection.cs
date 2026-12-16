using System.IO.Pipes;
using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Tests.Windows.Support;
using StreamJsonRpc;

namespace SecurityMonitor.Tests.Windows.Fakes;

internal sealed class FakeAgentConnection : IAsyncDisposable
{
    private readonly NamedPipeClientStream _pipe;
    private readonly JsonRpc _rpc;

    private FakeAgentConnection(NamedPipeClientStream pipe, JsonRpc rpc, IMonitorForAgent monitor)
    {
        _pipe = pipe;
        _rpc = rpc;
        Monitor = monitor;
    }

    public IMonitorForAgent Monitor { get; }

    public static async Task<FakeAgentConnection> ConnectAsync(string pipeName, IAgentService agent)
    {
        var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await pipe.ConnectAsync(5000);

        var rpc = ClientRpc.Create(pipe);
        rpc.AddLocalRpcTarget<IAgentService>(agent, options: null);
        IMonitorForAgent monitor = rpc.Attach<IMonitorForAgent>();
        rpc.StartListening();

        return new FakeAgentConnection(pipe, rpc, monitor);
    }

    public async ValueTask DisposeAsync()
    {
        _rpc.Dispose();
        await _pipe.DisposeAsync();
    }
}