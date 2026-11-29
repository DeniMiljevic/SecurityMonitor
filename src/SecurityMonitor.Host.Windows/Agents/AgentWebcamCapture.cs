using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;
using SecurityMonitor.Infrastructure.Windows.Sessions;

namespace SecurityMonitor.Host.Windows.Agents;

internal sealed class AgentWebcamCapture : IWebcamCapture
{
    private static readonly TimeSpan DefaultAnswerTimeout = TimeSpan.FromSeconds(15);
    private readonly AgentRegistry _registry;
    private readonly Func<uint?> _consoleSessionId;
    private readonly TimeSpan _answerTimeout;
    private readonly ILogger<AgentWebcamCapture> _logger;

    public AgentWebcamCapture(AgentRegistry registry, ILogger<AgentWebcamCapture> logger)
        : this(registry, WindowsSessions.ConsoleSessionId, DefaultAnswerTimeout, logger) { }

    internal AgentWebcamCapture(AgentRegistry registry, Func<uint?> consoleSessionId, TimeSpan answerTimeout, ILogger<AgentWebcamCapture> logger)
    {
        _registry = registry;
        _consoleSessionId = consoleSessionId;
        _answerTimeout = answerTimeout;
        _logger = logger;
    }

    public async Task<CaptureResult> CaptureAsync(CancellationToken ct = default)
    {
        uint? sessionId = _consoleSessionId();
        if (sessionId is null)
            return CaptureResult.Failed("No session is on the screen");

        IAgentService? agent = _registry.Find(sessionId.Value);
        if (agent is null)
            return CaptureResult.Failed($"No agent is running in session {sessionId}");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(_answerTimeout);

        try
        {
            return ToCaptureResult(await agent.CapturePhotoAsync(timeout.Token));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return CaptureResult.Failed("The agent did not answer in time");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning("The agent in session {SessionId} could not take the photo: {Error}", sessionId, ex.Message);
            return CaptureResult.Failed($"Agent error: {ex.Message}");
        }
    }

    private CaptureResult ToCaptureResult(AgentPhoto photo)
    {
        if (!photo.Succeeded)
            return CaptureResult.Failed(photo.FailureReason ?? "The agent could not take the photo");

        if (photo.Jpeg is null || photo.Jpeg.Length is 0 or > IAgentService.MaxPhotoBytes || !IsJpeg(photo.Jpeg))
        {
            _logger.LogWarning("The agent returned something that is not a valid photo");
            return CaptureResult.Failed("The agent returned an invalid photo");
        }

        return CaptureResult.Succeeded(photo.Jpeg);
    }

    private static bool IsJpeg(byte[] data) => data.Length >= 2 && data[0] == 0xFF && data[1] == 0xD8;
}
