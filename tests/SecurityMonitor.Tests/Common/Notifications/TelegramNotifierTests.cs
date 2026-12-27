using System.Globalization;
using System.Net;
using SecurityMonitor.Core.Configuration;
using SecurityMonitor.Core.Models;
using SecurityMonitor.Infrastructure.Common.Notifications;
using SecurityMonitor.Tests.Fakes;
using SecurityMonitor.Tests.TestData;

namespace SecurityMonitor.Tests.Common.Notifications;

public class TelegramNotifierTests
{
    private const string Token = "123456:SECRET-TOKEN";
    private const string ChatId = "42";

    private readonly FakeLogger<TelegramNotifier> _logger = new();

    [Fact]
    public async Task NotifyAsync_WithAPhoto_SendsThePhoto()
    {
        var http = FakeHttpMessageHandler.Working();

        await CreateNotifier(http).NotifyAsync(Incident(CaptureResult.Succeeded([0xFF, 0xD8, 0xFF])));

        FakeHttpMessageHandler.Request request = Assert.Single(http.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal($"https://api.telegram.org/bot{Token}/sendPhoto", request.Uri.AbsoluteUri);
        Assert.Equal("multipart/form-data", request.MediaType);
        Assert.Contains("image/jpeg", request.Body);
        Assert.Contains("Failed login on TEST-PC", request.Body);
    }

    [Fact]
    public async Task NotifyAsync_WithoutAPhoto_SendsAMessageToTheChat()
    {
        var http = FakeHttpMessageHandler.Working();

        await CreateNotifier(http).NotifyAsync(Incident(CaptureResult.Failed("No camera found")));

        FakeHttpMessageHandler.Request request = Assert.Single(http.Requests);
        Assert.Equal($"https://api.telegram.org/bot{Token}/sendMessage", request.Uri.AbsoluteUri);
        Assert.Equal("application/x-www-form-urlencoded", request.MediaType);
        Assert.Equal(ChatId, FormValue(request.Body, "chat_id"));
    }

    [Fact]
    public async Task NotifyAsync_MessageTellsWhatHappened()
    {
        var http = FakeHttpMessageHandler.Working();
        SecurityIncident incident = Incident(CaptureResult.Failed("No camera found"));

        await CreateNotifier(http).NotifyAsync(incident);

        string text = FormValue(Assert.Single(http.Requests).Body, "text");
        string time = incident.TriggeringEvent.Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        Assert.Contains("Failed login on TEST-PC", text);
        Assert.Contains("Method: Pin", text);
        Assert.Contains($"Time: {time}", text);
        Assert.Contains("Attempts: 3", text);
        Assert.Contains("Capture: no photo (No camera found)", text);
    }

    [Fact]
    public async Task NotifyWarningAsync_SendsTheWarningAsAMessage()
    {
        var http = FakeHttpMessageHandler.Working();

        await CreateNotifier(http).NotifyWarningAsync("Windows Boot Manager is first in the boot order");

        string text = FormValue(Assert.Single(http.Requests).Body, "text");
        Assert.Contains($"Security Monitor on {Environment.MachineName}", text);
        Assert.Contains("Windows Boot Manager is first in the boot order", text);
    }

    [Fact]
    public async Task NotifyAsync_TelegramRejectsTheRequest_ThrowsWithItsAnswer()
    {
        var http = FakeHttpMessageHandler.Answering(HttpStatusCode.BadRequest, """{"ok":false,"description":"Bad Request: chat not found"}""");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateNotifier(http).NotifyAsync(Incident(CaptureResult.Failed("No camera found"))));

        Assert.Contains("400", error.Message);
        Assert.Contains("chat not found", error.Message);
    }

    [Fact]
    public async Task NotifyAsync_TelegramRejectsTheRequest_ErrorDoesNotShowTheToken()
    {
        // The token is part of the URL, so an error that quoted the URL would put it in the log.
        var http = FakeHttpMessageHandler.Answering(HttpStatusCode.Unauthorized, """{"ok":false,"description":"Unauthorized"}""");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateNotifier(http).NotifyAsync(Incident(CaptureResult.Failed("No camera found"))));

        Assert.DoesNotContain(Token, error.Message);
    }

    [Fact]
    public async Task NotifyAsync_AfterSending_LogsWithoutTheToken()
    {
        await CreateNotifier(FakeHttpMessageHandler.Working()).NotifyAsync(Incident(CaptureResult.Succeeded([0xFF, 0xD8, 0xFF])));

        Assert.Contains(_logger.Entries, entry => entry.Message == "Telegram notification sent");
        Assert.DoesNotContain(_logger.Entries, entry => entry.Message.Contains(Token));
    }

    [Fact]
    public async Task NotifyAsync_LockedSession_NamesItsUser()
    {
        var http = FakeHttpMessageHandler.Working();

        await CreateNotifier(http).NotifyAsync(Incident(CaptureResult.Failed("No camera found")) with { LockedSessionUser = " test-user" });

        Assert.Contains("Locked session:  test-user", FormValue(Assert.Single(http.Requests).Body, "text"));
    }

    [Fact]
    public async Task NotifyAsync_NoLockedSession_LeavesTheLineOut()
    {
        var http = FakeHttpMessageHandler.Working();

        await CreateNotifier(http).NotifyAsync(Incident(CaptureResult.Failed("No camera found")));

        Assert.DoesNotContain("Locked session", FormValue(Assert.Single(http.Requests).Body, "text"));
    }

    [Fact]
    public async Task NotifyAsync_EventWithAUser_NamesIt()
    {
        var http = FakeHttpMessageHandler.Working();
        SecurityIncident incident = Incident(CaptureResult.Failed("No camera found")) with
        {
            TriggeringEvent = TestEvents.PinFailure() with { UserName = " test-user" }
        };

        await CreateNotifier(http).NotifyAsync(incident);

        Assert.Contains("User:  test-user", FormValue(Assert.Single(http.Requests).Body, "text"));
    }

    [Fact]
    public async Task NotifyAsync_EventWithoutAUser_LeavesTheLineOut()
    {
        var http = FakeHttpMessageHandler.Working();
        SecurityIncident incident = Incident(CaptureResult.Failed("No camera found")) with
        {
            TriggeringEvent = TestEvents.PinFailure() with { UserName = null }
        };

        await CreateNotifier(http).NotifyAsync(incident);

        Assert.DoesNotContain("User:", FormValue(Assert.Single(http.Requests).Body, "text"));
    }

    private TelegramNotifier CreateNotifier(FakeHttpMessageHandler http) =>
        new(new HttpClient(http), new TelegramOptions { Enabled = true, BotToken = Token, ChatId = ChatId }, _logger);

    private static SecurityIncident Incident(CaptureResult capture) =>
        new(TestEvents.PinFailure(), AuthenticationMethod.Pin, AttemptsInWindow: 3, capture);

    // The message is sent as a form ("chat_id=42&text=..."), with spaces written as "+".
    private static string FormValue(string body, string name) =>
        body.Split('&')
            .Select(pair => pair.Split('=', 2))
            .Where(parts => parts[0] == name)
            .Select(parts => Uri.UnescapeDataString(parts[1].Replace('+', ' ')))
            .Single();
}