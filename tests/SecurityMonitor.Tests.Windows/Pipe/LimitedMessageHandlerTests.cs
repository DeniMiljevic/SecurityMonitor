using System.Text;
using Nerdbank.Streams;
using SecurityMonitor.Host.Windows.Pipe;
using StreamJsonRpc;
using StreamJsonRpc.Protocol;
using StreamJsonRpc.Reflection;

namespace SecurityMonitor.Tests.Windows.Pipe;

public sealed class LimitedMessageHandlerTests
{
    private const int MaxMessageBytes = 1000;
    
    private readonly CancellationToken _ct = new CancellationTokenSource(TimeSpan.FromSeconds(5)).Token;
    private readonly Stream _sender;
    private readonly LimitedMessageHandler _handler;

    public LimitedMessageHandlerTests()
    {
        (Stream sender, Stream receiver) = FullDuplexStream.CreatePair();
        _sender = sender;
        _handler = new LimitedMessageHandler(receiver, MaxMessageBytes);
    }

    [Fact]
    public async Task ReadAsync_WithAMessageUnderTheLimit_ReturnsIt()
    {
        await SendAsync(Message("GetStatus"));

        JsonRpcMessage? message = await _handler.ReadAsync(_ct);

        Assert.Equal("GetStatus", Assert.IsAssignableFrom<JsonRpcRequest>(message).Method);
    }

    [Fact]
    public async Task ReadAsync_WithTwoMessages_ReturnsBoth()
    {
        await SendAsync(Message("First") + Message("Second"));

        JsonRpcMessage? first = await _handler.ReadAsync(_ct);
        // JsonRpc does this after every message; only then the handler releases its bytes.
        ((IJsonRpcMessageBufferManager)_handler).DeserializationComplete(first!);
        JsonRpcMessage? second = await _handler.ReadAsync(_ct);

        Assert.Equal("First", Assert.IsAssignableFrom<JsonRpcRequest>(first).Method);
        Assert.Equal("Second", Assert.IsAssignableFrom<JsonRpcRequest>(second).Method);
    }

    [Fact]
    public async Task ReadAsync_WithATooLargeContentLength_Throws()
    {
        // Only the headers are sent: the handler must refuse before the body arrives.
        await SendAsync($"Content-Length: {MaxMessageBytes + 1}\r\n\r\n");

        await Assert.ThrowsAsync<BadRpcHeaderException>(() => _handler.ReadAsync(_ct).AsTask());
    }

    [Fact]
    public async Task ReadAsync_WithHeadersThatNeverEnd_Throws()
    {
        await SendAsync(new string('A', 2000));

        await Assert.ThrowsAsync<BadRpcHeaderException>(() => _handler.ReadAsync(_ct).AsTask());
    }

    [Fact]
    public async Task ReadAsync_WhenTheSenderCloses_ReturnsNull()
    {
        await _sender.DisposeAsync();

        Assert.Null(await _handler.ReadAsync(_ct));
    }

    private static string Message(string method)
    {
        string json = $$"""{"jsonrpc":"2.0","id":1,"method":"{{method}}"}""";
        return $"Content-Length: {Encoding.UTF8.GetByteCount(json)}\r\n\r\n{json}";
    }

    private async Task SendAsync(string text)
    {
        await _sender.WriteAsync(Encoding.UTF8.GetBytes(text), _ct);
        await _sender.FlushAsync(_ct);
    }
}