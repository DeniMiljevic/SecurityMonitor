namespace SecurityMonitor.Core.Interfaces;

// Reads a built-in failed login with the same code as the real ones, so that a reader that has stopped
// working is noticed without waiting for someone to type a wrong password.
public interface IFailedLoginSelfCheck
{
    void Run();
}
