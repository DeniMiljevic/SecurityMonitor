using SecurityMonitor.Infrastructure.Linux.Journal;

namespace SecurityMonitor.Tests.Linux.Journal;

public sealed class JournalPositionTests
{
    private const string Entry = """{"__CURSOR":"s=1;i=10","MESSAGE":"first"}""";
    private const string LaterEntry = """{"__CURSOR":"s=1;i=11","MESSAGE":"second"}""";

    private readonly JournalPosition _position = new();

    [Fact]
    public void JournalctlArguments_NoEntryYet_StartsFromNow()
    {
        IReadOnlyList<string> arguments = _position.JournalctlArguments();

        Assert.Contains("--lines=0", arguments);
        Assert.DoesNotContain(arguments, argument => argument.StartsWith("--after-cursor", StringComparison.Ordinal));
    }

    [Fact]
    public void Remember_EntryWithACursor_GoesOnAfterIt()
    {
        _position.Remember(Entry);

        IReadOnlyList<string> arguments = _position.JournalctlArguments();
        Assert.Contains("--after-cursor=s=1;i=10", arguments);
        Assert.DoesNotContain("--lines=0", arguments);
    }

    [Fact]
    public void Remember_LaterEntry_GoesOnAfterTheLaterOne()
    {
        _position.Remember(Entry);
        _position.Remember(LaterEntry);

        Assert.Contains("--after-cursor=s=1;i=11", _position.JournalctlArguments());
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"MESSAGE":"no cursor"}""")]
    [InlineData("""{"__CURSOR":5}""")]
    public void Remember_LineWithoutACursor_KeepsTheLastOne(string line)
    {
        _position.Remember(Entry);

        Assert.Null(_position.Remember(line));
        Assert.Contains("--after-cursor=s=1;i=10", _position.JournalctlArguments());
    }

    [Fact]
    public void ForgetIfRefused_ErrorWithoutEntries_StartsFromNowAgain()
    {
        _position.Remember(Entry);

        Assert.True(_position.ForgetIfRefused(exitCode: 1, printedEntries: false));
        Assert.Contains("--lines=0", _position.JournalctlArguments());
    }

    [Fact]
    public void ForgetIfRefused_ErrorAfterEntries_KeepsTheCursor()
    {
        _position.Remember(Entry);

        Assert.False(_position.ForgetIfRefused(exitCode: 1, printedEntries: true));
        Assert.Contains("--after-cursor=s=1;i=10", _position.JournalctlArguments());
    }

    [Fact]
    public void ForgetIfRefused_NormalExit_KeepsTheCursor()
    {
        _position.Remember(Entry);

        Assert.False(_position.ForgetIfRefused(exitCode: 0, printedEntries: false));
        Assert.Contains("--after-cursor=s=1;i=10", _position.JournalctlArguments());
    }

    [Fact]
    public void ForgetIfRefused_NoCursor_HasNothingToForget() =>
        Assert.False(_position.ForgetIfRefused(exitCode: 1, printedEntries: false));

    [Fact]
    public void JournalctlArguments_SavedCursor_GoesOnAfterIt() =>
    Assert.Contains("--after-cursor=s=1;i=5", new JournalPosition("s=1;i=5").JournalctlArguments());

    [Fact]
    public void Remember_EntryWithACursor_ReturnsIt() =>
        Assert.Equal("s=1;i=10", _position.Remember(Entry));
}
