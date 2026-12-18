using SecurityMonitor.Infrastructure.Windows.WindowsEventLog;

namespace SecurityMonitor.Tests.Windows;

public sealed class FailedLoginSelfCheckTests
{
    [Fact]
    public void Run_ParserWorks_DoesNotThrow() =>
        new SecurityLogSelfCheck().Run();
}
