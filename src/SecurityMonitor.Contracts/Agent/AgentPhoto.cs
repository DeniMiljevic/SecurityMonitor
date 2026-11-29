namespace SecurityMonitor.Contracts.Agent;

public sealed record AgentPhoto(bool Succeeded, byte[]? Jpeg, string? FailureReason)
{
    public static AgentPhoto Captured(byte[] jpeg) => new(true, jpeg, null);

    public static AgentPhoto Failed(string reason) => new(false, null, reason);
}
