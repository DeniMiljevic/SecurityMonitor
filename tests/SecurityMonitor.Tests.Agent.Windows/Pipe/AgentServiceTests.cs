using Microsoft.Extensions.Logging.Abstractions;
using SecurityMonitor.Agent.Windows.Pipe;
using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Core.Models;
using SecurityMonitor.Tests.Agent.Windows.Fakes;

namespace SecurityMonitor.Tests.Agent.Windows.Pipe;

public sealed class AgentServiceTests
{
    [Fact]
    public async Task CapturePhotoAsync_CameraTakesAPhoto_ReturnsIt()
    {
        byte[] jpeg = [0xFF, 0xD8, 0xFF];

        AgentPhoto photo = await CapturePhotoAsync(CaptureResult.Succeeded(jpeg));

        Assert.Equal(AgentPhoto.Captured(jpeg), photo);
    }

    [Fact]
    public async Task CapturePhotoAsync_CameraFails_ReturnsTheReason()
    {
        AgentPhoto photo = await CapturePhotoAsync(CaptureResult.Failed("No camera found"));

        Assert.Equal(AgentPhoto.Failed("No camera found"), photo);
    }

    [Fact]
    public async Task CapturePhotoAsync_SuccessWithoutAPhoto_IsAFailure()
    {
        AgentPhoto photo = await CapturePhotoAsync(CaptureResult.Succeeded(null!));

        Assert.Equal(AgentPhoto.Failed("The photo could not be taken"), photo);
    }

    private static Task<AgentPhoto> CapturePhotoAsync(CaptureResult result) =>
        new AgentService(FakeWebcamCapture.Returning(result), NullLogger<AgentService>.Instance).CapturePhotoAsync(CancellationToken.None);
}