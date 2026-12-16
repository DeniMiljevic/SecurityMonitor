using System.Net;

namespace SecurityMonitor.Tests.Fakes;

internal sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly HttpStatusCode _status;
    private readonly string _answer;

    private FakeHttpMessageHandler(HttpStatusCode status, string answer)
    {
        _status = status;
        _answer = answer;
    }

    public List<Request> Requests { get; } = [];

    public static FakeHttpMessageHandler Working() => new(HttpStatusCode.OK, """{"ok":true}""");

    public static FakeHttpMessageHandler Answering(HttpStatusCode status, string answer) => new(status, answer);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        string body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
        Requests.Add(new Request(request.Method, request.RequestUri!, request.Content?.Headers.ContentType?.MediaType, body));

        return new HttpResponseMessage(_status) { Content = new StringContent(_answer) };
    }

    public sealed record Request(HttpMethod Method, Uri Uri, string? MediaType, string Body);
}
