using System.ComponentModel;
using SecurityMonitor.Infrastructure.Linux.Processes;

namespace SecurityMonitor.Tests.Linux.Processes;

// Runs dotnet as a real program, because it exists wherever these tests run.
public class ProcessCommandRunnerTests
{
    private readonly ProcessCommandRunner _runner = new();

    [Fact]
    public async Task RunAsync_CommandSucceeds_ReturnsTheOutput()
    {
        CommandResult result = await _runner.RunAsync("dotnet", ["--version"]);

        Assert.Equal(0, result.ExitCode);
        Assert.Matches(@"^\d+\.\d+", result.Output);
    }

    [Fact]
    public async Task RunAsync_CommandFails_ReturnsTheExitCode()
    {
        CommandResult result = await _runner.RunAsync("dotnet", ["--no-such-option-for-the-tests"]);

        Assert.NotEqual(0, result.ExitCode);
    }

    [Fact]
    public async Task RunAsync_NoSuchProgram_Throws() =>
        await Assert.ThrowsAsync<Win32Exception>(() => _runner.RunAsync("no-such-program-for-the-tests", []));

    [Fact]
    public async Task RunAsync_Canceled_Throws() =>
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _runner.RunAsync("dotnet", ["--version"], new CancellationToken(canceled: true)));
}