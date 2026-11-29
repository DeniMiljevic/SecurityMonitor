using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Agent.Windows.Pipe;

internal sealed class AgentService : IAgentService
{
    private readonly IWebcamCapture _camera;
    private readonly ILogger<AgentService> _logger;

    public AgentService(IWebcamCapture camera, ILogger<AgentService> logger)
    {
        _camera = camera;
        _logger = logger;
    }

    public async Task<AgentPhoto> CapturePhotoAsync(CancellationToken ct)
    {
        _logger.LogInformation("The monitoring service asked for a photo");

        CaptureResult result = await _camera.CaptureAsync(ct);

        return result.Success && result.JpegData is not null
            ? AgentPhoto.Captured(result.JpegData)
            : AgentPhoto.Failed(result.FailureReason ?? "The photo could not be taken");
    }
}
