using SecurityMonitor.Contracts.Agent;

namespace SecurityMonitor.Tests.Windows.Fakes;

internal sealed class FakeAgentService : IAgentService
{
    public static readonly byte[] SmallJpeg = [0xFF, 0xD8, 0xFF, 0xE0];

    public AgentPhoto Photo { get; set; } = AgentPhoto.Captured(SmallJpeg);
    public Exception? Error { get; set; }
    public bool NeverAnswers { get; set; }
    public int Calls { get; private set; }

    public async Task<AgentPhoto> CapturePhotoAsync(CancellationToken ct)
    {
        Calls++;

        if (NeverAnswers)
            await Task.Delay(Timeout.Infinite, ct);

        if (Error is not null)
            throw Error;

        return Photo;
    }
}
