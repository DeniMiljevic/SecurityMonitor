using System.Globalization;
using System.Text.Json;
using SecurityMonitor.Core.Configuration;
using SecurityMonitor.Core.Models;
using SecurityMonitor.Infrastructure.Common.Storage;
using SecurityMonitor.Tests.TestData;

namespace SecurityMonitor.Tests.Common.Storage;

public sealed class FileEvidenceStorageTests : IDisposable
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0];

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"SecurityMonitor.Tests.{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task SaveAsync_PutsTheIncidentInAFolderForItsLocalDateAndTime()
    {
        SecurityIncident incident = Incident(CaptureResult.Failed("No camera found"));

        string folder = await CreateStorage().SaveAsync(incident);

        DateTimeOffset local = incident.TriggeringEvent.Timestamp.ToLocalTime();
        string day = local.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string time = local.ToString("HH-mm-ss", CultureInfo.InvariantCulture);
        Assert.Equal(Path.Combine(_root, day, time), folder);
    }

    [Fact]
    public async Task SaveAsync_SavesTheIncidentDetails()
    {
        SecurityIncident incident = Incident(CaptureResult.Failed("No camera found"));

        JsonElement saved = await ReadEventAsync(await CreateStorage().SaveAsync(incident));

        Assert.Equal(incident.TriggeringEvent.Timestamp, saved.GetProperty("timestamp").GetDateTimeOffset());
        Assert.Equal("Pin", saved.GetProperty("authenticationMethod").GetString());
        Assert.Equal(3, saved.GetProperty("attemptsInWindow").GetInt32());
        Assert.Equal("TEST-PC", saved.GetProperty("computerName").GetString());
        Assert.Equal(JsonValueKind.Null, saved.GetProperty("userName").ValueKind);
    }

    [Fact]
    public async Task SaveAsync_WithAPhoto_SavesItNextToTheEvent()
    {
        string folder = await CreateStorage().SaveAsync(Incident(CaptureResult.Succeeded(Jpeg)));

        Assert.Equal(Jpeg, await File.ReadAllBytesAsync(Path.Combine(folder, "photo.jpg")));
        JsonElement saved = await ReadEventAsync(folder);
        Assert.True(saved.GetProperty("captureSucceeded").GetBoolean());
        Assert.Equal("photo.jpg", saved.GetProperty("photoFile").GetString());
    }

    [Fact]
    public async Task SaveAsync_WithoutAPhoto_SavesOnlyTheEventWithTheReason()
    {
        string folder = await CreateStorage().SaveAsync(Incident(CaptureResult.Failed("No camera found")));

        Assert.False(File.Exists(Path.Combine(folder, "photo.jpg")));
        JsonElement saved = await ReadEventAsync(folder);
        Assert.False(saved.GetProperty("captureSucceeded").GetBoolean());
        Assert.Equal("No camera found", saved.GetProperty("captureFailureReason").GetString());
        Assert.Equal(JsonValueKind.Null, saved.GetProperty("photoFile").ValueKind);
    }

    [Fact]
    public async Task SaveAsync_WithAnEmptyPhoto_SavesNoPhotoFile()
    {
        string folder = await CreateStorage().SaveAsync(Incident(CaptureResult.Succeeded([])));

        Assert.False(File.Exists(Path.Combine(folder, "photo.jpg")));
    }

    [Fact]
    public async Task SaveAsync_TwoIncidentsInTheSameSecond_GetSeparateFolders()
    {
        FileEvidenceStorage storage = CreateStorage();
        SecurityIncident incident = Incident(CaptureResult.Failed("No camera found"));

        string first = await storage.SaveAsync(incident);
        string second = await storage.SaveAsync(incident);

        Assert.Equal($"{first}_2", second);
    }

    [Fact]
    public async Task SaveAsync_WindowsEvent_SavesTheWindowsDetails()
    {
        string folder = await CreateStorage().SaveAsync(Incident(CaptureResult.Failed("No camera found")));

        JsonElement windows = (await ReadEventAsync(folder)).GetProperty("windows");
        Assert.Equal(4625, windows.GetProperty("eventId").GetInt32());
        Assert.Equal(2, windows.GetProperty("logonType").GetInt32());
        Assert.Equal("0xC000006D", windows.GetProperty("failureStatus").GetString());
        Assert.Equal("0xC0000380", windows.GetProperty("failureSubStatus").GetString());
    }

    [Fact]
    public async Task SaveAsync_LockedSessionUser_IsSavedWithTheWindowsDetails()
    {
        SecurityIncident incident = Incident(CaptureResult.Failed("No camera found")) with { LockedSessionUser = " test-user" };

        JsonElement windows = (await ReadEventAsync(await CreateStorage().SaveAsync(incident))).GetProperty("windows");

        Assert.Equal(" test-user", windows.GetProperty("lockedSessionUser").GetString());
    }

    [Fact]
    public async Task SaveAsync_LinuxEvent_SavesTheLinuxDetailsInstead()
    {
        SecurityIncident incident = Incident(CaptureResult.Failed("No camera found"), TestEvents.LinuxFailure(), AuthenticationMethod.Password);

        JsonElement saved = await ReadEventAsync(await CreateStorage().SaveAsync(incident));

        Assert.Equal("lightdm", saved.GetProperty("linux").GetProperty("service").GetString());
        Assert.Equal(":0", saved.GetProperty("linux").GetProperty("terminal").GetString());
        Assert.False(saved.TryGetProperty("windows", out _));
    }

    [Fact]
    public async Task SaveAsync_SavesOnlyTheKnownFields()
    {
        // A new field in event.json has to be a deliberate choice: evidence must never hold credentials.
        string folder = await CreateStorage().SaveAsync(Incident(CaptureResult.Failed("No camera found")));

        JsonElement saved = await ReadEventAsync(folder);

        Assert.Equal(
            ["attemptsInWindow", "authenticationMethod", "captureFailureReason", "captureSucceeded", "computerName",
             "photoFile", "sourceNetworkAddress", "timestamp", "userName", "windows"],
            Names(saved));
        Assert.Equal(
            ["domain", "eventId", "failureStatus", "failureSubStatus", "lockedSessionUser", "logonType", "workstationName"],
            Names(saved.GetProperty("windows")));
    }

    [Fact]
    public async Task SaveAsync_ExpandsEnvironmentVariablesInTheDirectory()
    {
        string variable = $"SECURITYMONITOR_TEST_{Guid.NewGuid():N}";
        Environment.SetEnvironmentVariable(variable, _root);
        try
        {
            var storage = new FileEvidenceStorage(new SecurityMonitorOptions { EvidenceDirectory = Path.Combine($"%{variable}%", "Evidence") });

            string folder = await storage.SaveAsync(Incident(CaptureResult.Failed("No camera found")));

            Assert.StartsWith(Path.Combine(_root, "Evidence"), folder);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }
    }

    private FileEvidenceStorage CreateStorage() => new(new SecurityMonitorOptions { EvidenceDirectory = _root });

    private static SecurityIncident Incident(CaptureResult capture, FailedLoginEvent? e = null, AuthenticationMethod method = AuthenticationMethod.Pin) =>
        new(e ?? TestEvents.PinFailure(), method, AttemptsInWindow: 3, capture);

    private static async Task<JsonElement> ReadEventAsync(string folder)
    {
        using JsonDocument document = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(folder, "event.json")));
        return document.RootElement.Clone();
    }

    private static string[] Names(JsonElement element) =>
        element.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ToArray();
}