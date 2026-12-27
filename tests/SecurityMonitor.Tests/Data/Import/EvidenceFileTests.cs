using System.Text.Json;
using SecurityMonitor.Infrastructure.Data.Entities;
using SecurityMonitor.Infrastructure.Data.Import;

namespace SecurityMonitor.Tests.Data.Import;

public class EvidenceFileTests
{
    private const string Folder = @"C:\evidence\2026-12-24\19-25-36";

    [Fact]
    public void ToIncident_CurrentForm_ReadsEveryColumn()
    {
        const string json = """
            {
              "timestamp": "2026-12-24T19:25:36+01:00",
              "authenticationMethod": "Pin",
              "userName": null,
              "sourceNetworkAddress": null,
              "computerName": "TEST-PC",
              "attemptsInWindow": 3,
              "captureSucceeded": false,
              "captureFailureReason": "Camera is in use",
              "photoFile": null,
              "windows": {
                "eventId": 4625,
                "logonType": 2,
                "failureStatus": "0xC000006D",
                "failureSubStatus": "0xC000006A",
                "lockedSessionUser": "test-user"
              }
            }
            """;

        IncidentEntity incident = EvidenceFile.ToIncident(json, Folder);

        Assert.Equal(new DateTime(2026, 12, 24, 18, 25, 36, DateTimeKind.Utc), incident.TimestampUtc);
        Assert.Equal("Pin", incident.AuthenticationMethod);
        Assert.Null(incident.UserName);
        Assert.Equal("test-user", incident.LockedSessionUser);
        Assert.Equal("TEST-PC", incident.ComputerName);
        Assert.Equal(3, incident.AttemptsInWindow);
        Assert.False(incident.CaptureSucceeded);
        Assert.Equal("Camera is in use", incident.CaptureFailureReason);
        Assert.Equal(Folder, incident.EvidenceFolder);
    }

    [Fact]
    public void ToIncident_OldFlatForm_ReadsEveryColumn()
    {
        const string json = """
            {
              "timestamp": "2026-10-11T20:28:20+02:00",
              "eventId": 4625,
              "logonType": 2,
              "authenticationMethod": "Password",
              "userName": "test-user",
              "domain": "TEST-PC",
              "failureStatus": "0xC000006D",
              "failureSubStatus": "0xC000006A",
              "sourceNetworkAddress": "127.0.0.1",
              "workstationName": "TEST-PC",
              "computerName": "TEST-PC",
              "attemptsInWindow": 3,
              "captureSucceeded": true,
              "captureFailureReason": null,
              "photoFile": "photo.jpg"
            }
            """;

        IncidentEntity incident = EvidenceFile.ToIncident(json, Folder);

        Assert.Equal(new DateTime(2026, 10, 11, 18, 28, 20, DateTimeKind.Utc), incident.TimestampUtc);
        Assert.Equal("Password", incident.AuthenticationMethod);
        Assert.Equal("test-user", incident.UserName);
        Assert.Null(incident.LockedSessionUser);
        Assert.Equal("TEST-PC", incident.ComputerName);
        Assert.Equal(3, incident.AttemptsInWindow);
        Assert.True(incident.CaptureSucceeded);
        Assert.Null(incident.CaptureFailureReason);
    }

    [Fact]
    public void ToIncident_RequiredFieldIsMissing_Throws()
    {
        const string json = """
            { "timestamp": "2026-12-24T19:25:36+01:00", "authenticationMethod": "Pin", "attemptsInWindow": 3, "captureSucceeded": false }
            """;

        Assert.Throws<JsonException>(() => EvidenceFile.ToIncident(json, Folder));
    }

    [Fact]
    public void ToIncident_RequiredFieldIsNull_Throws()
    {
        const string json = """
            { "timestamp": "2026-12-24T19:25:36+01:00", "authenticationMethod": "Pin", "computerName": null, "attemptsInWindow": 3, "captureSucceeded": false }
            """;

        Assert.Throws<JsonException>(() => EvidenceFile.ToIncident(json, Folder));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{ \"timestamp\": ")]
    public void ToIncident_FileIsNotAnIncident_Throws(string json) =>
        Assert.Throws<JsonException>(() => EvidenceFile.ToIncident(json, Folder));
}