using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Core.Models;
using SecurityMonitor.Host.Windows.Agents;
using SecurityMonitor.Tests.Windows.Fakes;

namespace SecurityMonitor.Tests.Windows.Agents;

public sealed class AgentWebcamCaptureTests
{
    private readonly AgentRegistry _registry = new();
    private readonly FakeAgentService _agent = new();

    [Fact]
    public async Task CaptureAsync_WithoutASessionOnTheScreen_Fails()
    {
        CaptureResult result = await CreateCapture(consoleSession: null).CaptureAsync();

        AssertFailed("No session is on the screen", result);
    }

    [Fact]
    public async Task CaptureAsync_WithoutAnAgentInThatSession_Fails()
    {
        CaptureResult result = await CreateCapture(consoleSession: 7).CaptureAsync();

        AssertFailed("No agent is running in session 7", result);
    }

    [Fact]
    public async Task CaptureAsync_AsksOnlyTheAgentOfTheSessionOnTheScreen()
    {
        var otherAgent = new FakeAgentService();
        _registry.Add(7, otherAgent);
        _registry.Add(8, _agent);

        await CreateCapture(consoleSession: 8).CaptureAsync();

        Assert.Equal(1, _agent.Calls);
        Assert.Equal(0, otherAgent.Calls);
    }

    [Fact]
    public async Task CaptureAsync_WithAValidPhoto_ReturnsIt()
    {
        _registry.Add(7, _agent);

        CaptureResult result = await CreateCapture(consoleSession: 7).CaptureAsync();

        Assert.True(result.Success);
        Assert.Equal(FakeAgentService.SmallJpeg, result.JpegData);
    }

    [Fact]
    public async Task CaptureAsync_WhenTheAgentFails_ReturnsItsReason()
    {
        _agent.Photo = AgentPhoto.Failed("Camera access denied");
        _registry.Add(7, _agent);

        CaptureResult result = await CreateCapture(consoleSession: 7).CaptureAsync();

        AssertFailed("Camera access denied", result);
    }

    [Fact]
    public async Task CaptureAsync_WithSomethingThatIsNotAJpeg_Fails()
    {
        _agent.Photo = AgentPhoto.Captured(Encoding.ASCII.GetBytes("not a photo"));
        _registry.Add(7, _agent);

        CaptureResult result = await CreateCapture(consoleSession: 7).CaptureAsync();

        AssertFailed("The agent returned an invalid photo", result);
    }

    [Fact]
    public async Task CaptureAsync_WithATooLargePhoto_Fails()
    {
        byte[] tooLarge = new byte[IAgentService.MaxPhotoBytes + 1];
        tooLarge[0] = 0xFF;
        tooLarge[1] = 0xD8;
        _agent.Photo = AgentPhoto.Captured(tooLarge);
        _registry.Add(7, _agent);

        CaptureResult result = await CreateCapture(consoleSession: 7).CaptureAsync();

        AssertFailed("The agent returned an invalid photo", result);
    }

    [Fact]
    public async Task CaptureAsync_WhenTheAgentDoesNotAnswer_FailsAfterTheTimeout()
    {
        _agent.NeverAnswers = true;
        _registry.Add(7, _agent);

        CaptureResult result = await CreateCapture(consoleSession: 7).CaptureAsync();

        AssertFailed("The agent did not answer in time", result);
    }

    [Fact]
    public async Task CaptureAsync_WhenTheConnectionBreaks_Fails()
    {
        _agent.Error = new IOException("Pipe is broken");
        _registry.Add(7, _agent);

        CaptureResult result = await CreateCapture(consoleSession: 7).CaptureAsync();

        AssertFailed("Agent error: Pipe is broken", result);
    }

    private AgentWebcamCapture CreateCapture(uint? consoleSession) =>
        new(_registry, () => consoleSession, TimeSpan.FromMilliseconds(100), NullLogger<AgentWebcamCapture>.Instance);

    private static void AssertFailed(string expectedReason, CaptureResult result)
    {
        Assert.False(result.Success);
        Assert.Equal(expectedReason, result.FailureReason);
    }
}