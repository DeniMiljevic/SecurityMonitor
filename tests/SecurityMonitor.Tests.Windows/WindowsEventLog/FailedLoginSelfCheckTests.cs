using SecurityMonitor.Infrastructure.Windows.WindowsEventLog;

namespace SecurityMonitor.Tests.Windows.WindowsEventLog;

public sealed class FailedLoginSelfCheckTests
{
    [Fact]
    public void Run_ParserWorks_DoesNotThrow() =>
        new SecurityLogSelfCheck().Run();
}
