using System.IO.Pipes;
using System.Security.Principal;
using Microsoft.Extensions.Options;
using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Host.Windows.Agents;
using SecurityMonitor.Host.Windows.Configuration;
using SecurityMonitor.Host.Windows.Pipe;
using SecurityMonitor.Infrastructure.Windows.Security;
using SecurityMonitor.Infrastructure.Windows.Sessions;
using StreamJsonRpc;

namespace SecurityMonitor.Host.Windows.Workers;

internal sealed class AgentPipeListener : BackgroundService
{
    private const int MaxMessageBytes = IAgentService.MaxPhotoBytes / 3 * 4 + 64 * 1024;

    private readonly AgentRegistry _registry;
    private readonly IMonitorForAgent _monitor;
    private readonly string _pipeName;
    private readonly IReadOnlyList<string> _users;
    private readonly ILogger<AgentPipeListener> _logger;

    public AgentPipeListener(AgentRegistry registry, IMonitorForAgent monitor, IOptions<AgentOptions> options, ILogger<AgentPipeListener> logger)
        : this(registry, monitor, AgentPipe.Name, options.Value.Users, logger) { }

    internal AgentPipeListener(AgentRegistry registry, IMonitorForAgent monitor, string pipeName, IReadOnlyList<string> users, ILogger<AgentPipeListener> logger)
    {
        _registry = registry;
        _monitor = monitor;
        _pipeName = pipeName;
        _users = users;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        List<SecurityIdentifier> clients = ResolveClients();

        if (clients.Count == 0)
        {
            _logger.LogWarning("No account in Agent:Users exists, so no agent can connect and the service takes no photos");
            return;
        }

        bool firstInstance = true;

        while (!ct.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = await AcceptAsync(clients, firstInstance, ct);
            if (pipe is null)
                return;

            firstInstance = false;
            _ = ServeAsync(pipe, ct);
        }
    }

    private List<SecurityIdentifier> ResolveClients()
    {
        var clients = new List<SecurityIdentifier>();

        foreach (string user in _users)
        {
            SecurityIdentifier? client = WindowsAccounts.TryResolve(user);

            if (client is null)
                _logger.LogWarning("Account {Account} in Agent:Users does not exist", user);
            else
                clients.Add(client);
        }

        return clients;
    }

    private async Task<NamedPipeServerStream?> AcceptAsync(List<SecurityIdentifier> clients, bool firstInstance, CancellationToken ct)
    {
        NamedPipeServerStream? pipe = null;

        try
        {
            pipe = RestrictedPipe.Create(_pipeName, clients, firstInstance);

            if (firstInstance)
                _logger.LogInformation("Agent pipe {Pipe} is open for {Users}", _pipeName, string.Join(", ", _users));

            await pipe.WaitForConnectionAsync(ct);
            return pipe;
        }
        catch (OperationCanceledException)
        {
            // The service is stopping.
        }
        catch (UnauthorizedAccessException) when (firstInstance)
        {
            // FirstPipeInstance refuses a name that already exists, and Windows reports that as access denied.
            _logger.LogError("Agent pipe {Pipe} already exists, so no agent can reach this process. Is the SecurityMonitor service already running?", _pipeName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Agent pipe {Pipe} stopped accepting connections, so the service takes no photos", _pipeName);
        }

        if (pipe is not null)
            await pipe.DisposeAsync();

        return null;
    }

    private async Task ServeAsync(NamedPipeServerStream pipe, CancellationToken ct)
    {
        uint sessionId = 0;
        IAgentService? agent = null;

        await using (pipe)
        {
            try
            {
                sessionId = WindowsSessions.ClientSessionId(pipe);

                using var rpc = new JsonRpc(new LimitedMessageHandler(pipe, MaxMessageBytes));
                rpc.AddLocalRpcTarget<IMonitorForAgent>(_monitor, options: null);
                agent = rpc.Attach<IAgentService>();
                rpc.StartListening();

                _registry.Add(sessionId, agent);
                _logger.LogInformation("Agent connected from session {SessionId}", sessionId);

                await rpc.Completion.WaitAsync(ct);
                _logger.LogInformation("Agent from session {SessionId} disconnected", sessionId);
            }
            catch (OperationCanceledException)
            {
                // The service is stopping.
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "A connection on agent pipe {Pipe} ended with an error", _pipeName);
            }
            finally
            {
                if (agent is not null)
                    _registry.Remove(sessionId, agent);
            }
        }
    }
}