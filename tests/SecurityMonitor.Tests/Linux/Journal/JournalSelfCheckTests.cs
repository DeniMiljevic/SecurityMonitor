using SecurityMonitor.Infrastructure.Linux.Journal;

namespace SecurityMonitor.Tests.Linux.Journal;

public class JournalSelfCheckTests
{
    [Fact]
    public void Run_ParserWorks_DoesNotThrow() =>
        new JournalSelfCheck().Run();
}
