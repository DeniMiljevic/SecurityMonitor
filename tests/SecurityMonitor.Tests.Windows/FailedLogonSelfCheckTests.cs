using SecurityMonitor.Infrastructure.Windows.WindowsEventLog;

namespace SecurityMonitor.Tests.Windows;

public sealed class FailedLogonSelfCheckTests
{
    [Fact]
    public void Run_ParserWorks_DoesNotThrow() =>
        new FailedLogonSelfCheck().Run();
}
