using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Tests.Fakes;

internal sealed class FakeFailedLoginClassifier : IFailedLoginClassifier
{
    private FakeFailedLoginClassifier() { }

    public static FakeFailedLoginClassifier ThatThrows() => new();

    public bool IsPhysicalAttempt(FailedLoginEvent loginEvent) =>
        throw new InvalidOperationException("Simulated classifier failure");

    public AuthenticationMethod GetAuthenticationMethod(FailedLoginEvent loginEvent) =>
        throw new InvalidOperationException("Simulated classifier failure");
}
