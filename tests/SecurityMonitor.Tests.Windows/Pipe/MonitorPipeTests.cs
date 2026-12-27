using System.IO.Pipes;
using System.Security.Principal;
using SecurityMonitor.Contracts.Monitor;
using SecurityMonitor.Host.Windows.Workers;
using SecurityMonitor.Infrastructure.Windows.Security;
using SecurityMonitor.Tests.Windows.Fakes;
using SecurityMonitor.Tests.Windows.Support;
using StreamJsonRpc;

namespace SecurityMonitor.Tests.Windows.Pipe;

public sealed class MonitorPipeTests
{
    private static readonly MonitorStatus Status = new("1.2.3.4", DateTimeOffset.UnixEpoch, IncidentCount: 5);
    private static readonly IReadOnlyList<IncidentSummary> Incidents =
    [
        new(1, new DateTimeOffset(2026, 10, 10, 20, 0, 0, TimeSpan.Zero), "Pin", "user", "test-user", "PC", 3, false, "No camera found")
    ];
    private static readonly string CurrentUser = WindowsIdentity.GetCurrent().Name;
    private readonly string _pipeName = $"SecurityMonitor.Tests.{Guid.NewGuid():N}";
    private readonly FakeLogger<MonitorPipeListener> _logger = new();

    [Fact]
    public async Task AllowedAccount_GetsTheStatus()
    {
        using MonitorPipeListener listener = await StartListenerAsync(clientAccount: CurrentUser);

        Assert.Equal(Status, await CallOverPipeAsync(monitor => monitor.GetStatusAsync(CancellationToken.None)));

        await listener.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task AllowedAccount_GetsTheIncidents()
    {
        using MonitorPipeListener listener = await StartListenerAsync(clientAccount: CurrentUser);

        Assert.Equal(Incidents, await CallOverPipeAsync(monitor => monitor.GetIncidentsAsync(10, CancellationToken.None)));

        await listener.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task TooLargeRequest_DisconnectsTheClient()
    {
        using MonitorPipeListener listener = await StartListenerAsync(clientAccount: CurrentUser);
        // A real API client cannot send this; a malicious one calls the method by name.
        string tooLarge = new('x', 100 * 1024);

        Exception error = await Assert.ThrowsAnyAsync<Exception>(() => InvokeOverPipeAsync(
            rpc => rpc.InvokeWithCancellationAsync<MonitorStatus>(nameof(IMonitorService.GetStatusAsync), [tooLarge], CancellationToken.None)));

        // The service hangs up after the headers. The client notices it either while it is still
        // writing the request (IOException) or while it waits for the answer (ConnectionLostException).
        Assert.True(error is IOException or ConnectionLostException, $"Unexpected {error.GetType().Name}: {error.Message}");

        await listener.StopAsync(CancellationToken.None);
    }

    [Fact]
    public void Pipe_GrantsAccessOnlyToTheServerAndTheClient()
    {
        SecurityIdentifier server = WindowsIdentity.GetCurrent().User!;
        var client = new SecurityIdentifier(WellKnownSidType.LocalServiceSid, null);

        using NamedPipeServerStream pipe = RestrictedPipe.Create(_pipeName, [client], firstInstance: true);
        PipeSecurity security = pipe.GetAccessControl();

        string[] identities = security
            .GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier))
            .Cast<PipeAccessRule>()
            .Select(rule => rule.IdentityReference.Value)
            .Order()
            .ToArray();

        Assert.True(security.AreAccessRulesProtected);
        Assert.Equal(new[] { server.Value, client.Value }.Order(), identities);
    }

    [Fact]
    public async Task TakenPipeName_IsNotShared()
    {
        using var squatter = new NamedPipeServerStream(_pipeName, PipeDirection.InOut,
            NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

        using MonitorPipeListener listener = await StartListenerAsync(clientAccount: CurrentUser);

        await listener.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task OpenedPipe_IsReported()
    {
        using MonitorPipeListener listener = await StartListenerAsync(clientAccount: CurrentUser);

        await WaitUntilAsync(() => _logger.Entries.Any(entry => entry.Message.Contains("is open for")));

        await listener.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task TakenPipeName_IsNotReportedAsOpen()
    {
        using var squatter = new NamedPipeServerStream(_pipeName, PipeDirection.InOut,
            NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

        using MonitorPipeListener listener = await StartListenerAsync(clientAccount: CurrentUser);
        await listener.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.DoesNotContain(_logger.Entries, entry => entry.Message.Contains("is open for"));
    }

    private async Task<MonitorPipeListener> StartListenerAsync(string clientAccount)
    {
        var listener = new MonitorPipeListener(new FakeMonitorService(Status, Incidents), _pipeName, clientAccount, _logger);
        await listener.StartAsync(CancellationToken.None);

        return listener;
    }

    private Task<T> CallOverPipeAsync<T>(Func<IMonitorService, Task<T>> call) =>
        InvokeOverPipeAsync(rpc => call(rpc.Attach<IMonitorService>()));

    private async Task<T> InvokeOverPipeAsync<T>(Func<JsonRpc, Task<T>> invoke)
    {
        await using var pipe = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await pipe.ConnectAsync(5000);

        using var rpc = ClientRpc.Create(pipe);
        rpc.StartListening();

        return await invoke(rpc);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        while (!condition())
            await Task.Delay(20, timeout.Token);
    }
}