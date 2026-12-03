using System.Buffers;
using System.IO.Pipelines;
using System.Text;
using StreamJsonRpc;
using StreamJsonRpc.Protocol;

namespace SecurityMonitor.Host.Windows.Pipe;

// HeaderDelimitedMessageHandler reads a whole message into memory, whatever its
// Content-Length says. This handler looks at the headers first and ends the
// connection when they are too long or announce a message that is too large.
internal sealed class LimitedMessageHandler : HeaderDelimitedMessageHandler
{
    private const int MaxHeaderBytes = 1024;
    private const string ContentLengthHeader = "Content-Length:";
    
    private static readonly byte[] HeaderEnd = "\r\n\r\n"u8.ToArray();
    private readonly int _maxMessageBytes;

    public LimitedMessageHandler(Stream stream, int maxMessageBytes)
        : base(stream, new SystemTextJsonFormatter())
    {
        _maxMessageBytes = maxMessageBytes;
    }

    protected override async ValueTask<JsonRpcMessage?> ReadCoreAsync(CancellationToken ct)
    {
        await CheckHeaderAsync(ct);
        return await base.ReadCoreAsync(ct);
    }

    private async Task CheckHeaderAsync(CancellationToken ct)
    {
        PipeReader reader = Reader!;

        while (true)
        {
            ReadResult result = await reader.ReadAsync(ct);
            byte[] start = result.Buffer.Slice(0, Math.Min(result.Buffer.Length, MaxHeaderBytes)).ToArray();
            int headerEnd = start.AsSpan().IndexOf(HeaderEnd);

            if (headerEnd >= 0)
            {
                reader.AdvanceTo(result.Buffer.Start);
                CheckContentLength(Encoding.ASCII.GetString(start, 0, headerEnd));
                return;
            }

            if (result.Buffer.Length >= MaxHeaderBytes)
            {
                reader.AdvanceTo(result.Buffer.Start);
                throw new BadRpcHeaderException($"The headers are longer than {MaxHeaderBytes} bytes.");
            }

            if (result.IsCompleted)
            {
                reader.AdvanceTo(result.Buffer.Start);
                return;
            }

            reader.AdvanceTo(result.Buffer.Start, result.Buffer.End);
        }
    }

    private void CheckContentLength(string headers)
    {
        foreach (string line in headers.Split("\r\n"))
        {
            if (!line.StartsWith(ContentLengthHeader, StringComparison.Ordinal))
                continue;

            if (long.TryParse(line.AsSpan(ContentLengthHeader.Length), out long length) && length > _maxMessageBytes)
                throw new BadRpcHeaderException($"The message has {length} bytes, more than the allowed {_maxMessageBytes}.");
        }
    }
}
