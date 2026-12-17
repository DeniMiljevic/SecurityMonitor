using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Tests.Agent.Windows.Fakes;

internal sealed class FakeWebcamCapture : IWebcamCapture
{
    private readonly CaptureResult _result;

    private FakeWebcamCapture(CaptureResult result) => _result = result;

    public static FakeWebcamCapture Returning(CaptureResult result) => new(result);

    public Task<CaptureResult> CaptureAsync(CancellationToken ct = default) => Task.FromResult(_result);
}
