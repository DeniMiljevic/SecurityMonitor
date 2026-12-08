using SecurityMonitor.Contracts.Agent;

namespace SecurityMonitor.Tests.Agent.Windows.Fakes;

internal sealed class FakeAgentService : IAgentService
{
    public static readonly byte[] SmallJpeg = [0xFF, 0xD8, 0xFF, 0xE0];

    public Task<AgentPhoto> CapturePhotoAsync(CancellationToken ct) => Task.FromResult(AgentPhoto.Captured(SmallJpeg));
}
