using SecurityMonitor.Core.Models;
using SecurityMonitor.Core.Services;
using SecurityMonitor.Infrastructure.Windows.WindowsEventLog;
using SecurityMonitor.Tests.Windows.TestData;

namespace SecurityMonitor.Tests.Windows.WindowsEventLog;

// The real entries go through the same parser and classifier as in the service.
public sealed class FailedLoginClassificationTests
{
    private readonly WindowsFailedLoginClassifier _classifier = new();

    [Fact]
    public void RealWrongPin_IsAPhysicalPinAttempt()
    {
        WindowsFailedLoginEvent loginEvent = FailedLoginXml.Parse(FailedLoginRecords.WrongPin);

        Assert.True(_classifier.IsPhysicalAttempt(loginEvent));
        Assert.Equal(AuthenticationMethod.Pin, _classifier.GetAuthenticationMethod(loginEvent));
    }

    [Fact]
    public void RealNetworkLogon_IsIgnored()
    {
        WindowsFailedLoginEvent loginEvent = FailedLoginXml.Parse(FailedLoginRecords.NetworkLogon);

        Assert.False(_classifier.IsPhysicalAttempt(loginEvent));
    }

    [Fact]
    public void WrongPassword_IsAPhysicalPasswordAttempt()
    {
        WindowsFailedLoginEvent loginEvent = FailedLoginXml.Parse(FailedLoginRecords.WrongPassword);

        Assert.True(_classifier.IsPhysicalAttempt(loginEvent));
        Assert.Equal(AuthenticationMethod.Password, _classifier.GetAuthenticationMethod(loginEvent));
        Assert.Equal("test-user", loginEvent.UserName);
    }
}