using System.IO.Pipes;
using SecurityMonitor.Agent.Windows.Pipe;
using SecurityMonitor.Contracts.Agent;
using StreamJsonRpc;

namespace SecurityMonitor.Agent.Windows.Workers;

internal sealed class MonitorConnector : BackgroundService
{
    private static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DefaultAccessDeniedRetryDelay = TimeSpan.FromMinutes(1);
    private readonly IAgentService _agent;
    private readonly MonitorConnection _connection;
    private readonly string _pipeName;
    private readonly TimeSpan _retryDelay;
    private readonly TimeSpan _accessDeniedRetryDelay;
    private readonly ILogger<MonitorConnector> _logger;

    public MonitorConnector(IAgentService agent, MonitorConnection connection, IConfiguration config, ILogger<MonitorConnector> logger)
        : this(agent, connection, config["Agent:PipeName"] ?? AgentPipe.Name, DefaultRetryDelay, DefaultAccessDeniedRetryDelay, logger) { }

    internal MonitorConnector(IAgentService agent, MonitorConnection connection, string pipeName, TimeSpan retryDelay,
        TimeSpan accessDeniedRetryDelay, ILogger<MonitorConnector> logger)
    {
        _agent = agent;
        _connection = connection;
        _pipeName = pipeName;
        _retryDelay = retryDelay;
        _accessDeniedRetryDelay = accessDeniedRetryDelay;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TimeSpan delay = _retryDelay;

            try
            {
                await ServeOneConnectionAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (UnauthorizedAccessException)
            {
                _logger.LogError("This account may not connect to the monitoring service. Add it to Agent:Users on this PC");
                delay = _accessDeniedRetryDelay;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("The connection to the monitoring service ended: {Error}", ex.Message);
            }

            try
            {
                await Task.Delay(delay, ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task ServeOneConnectionAsync(CancellationToken ct)
    {
        await using var pipe = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);

        _logger.LogInformation("Waiting for the monitoring service");
        await pipe.ConnectAsync(ct);
        _logger.LogInformation("Connected to the monitoring service");

        using var rpc = new JsonRpc(new HeaderDelimitedMessageHandler(pipe, new SystemTextJsonFormatter()));
        rpc.AddLocalRpcTarget<IAgentService>(_agent, options: null);
        IMonitorForAgent monitor = rpc.Attach<IMonitorForAgent>();
        rpc.StartListening();

        _connection.Set(monitor);

        try
        {
            await rpc.Completion.WaitAsync(ct);
        }
        finally
        {
            _connection.Set(null);
        }

        _logger.LogWarning("The monitoring service closed the connection");
    }
}