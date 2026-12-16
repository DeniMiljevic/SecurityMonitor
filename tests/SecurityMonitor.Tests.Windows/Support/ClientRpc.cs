using StreamJsonRpc;

namespace SecurityMonitor.Tests.Windows.Support;

// How a client connects to a service pipe, in one place so the pipe tests and FakeAgentConnection
// build the JsonRpc the same way. The API's MonitorClient keeps its own copy, so Contracts can stay
// free of StreamJsonRpc.
internal static class ClientRpc
{
    public static JsonRpc Create(Stream pipe) =>
        new(new HeaderDelimitedMessageHandler(pipe, new SystemTextJsonFormatter()));
}
