using SecurityMonitor.Infrastructure.Linux.Journal;

namespace SecurityMonitor.Tests.Infrastructure;

public class JournalSelfCheckTests
{
    [Fact]
    public void Run_ParserWorks_DoesNotThrow() =>
        new JournalSelfCheck().Run();
}
