using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;
using Windows.Devices.Enumeration;
using Windows.Media.Capture;
using Windows.Media.MediaProperties;
using Windows.Storage.Streams;

namespace SecurityMonitor.Infrastructure.Windows.Webcam;

public sealed class WindowsWebcamCapture : IWebcamCapture, IDisposable
{
    private readonly Func<CancellationToken, Task<TakenPhoto?>> _takePhoto;
    private readonly ILogger<WindowsWebcamCapture> _logger;
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);

    public WindowsWebcamCapture(ILogger<WindowsWebcamCapture> logger)
        : this(TakePhotoAsync, logger)
    {
    }

    // Lets a test play the part of the camera, so that the results and the errors can be checked without one.
    internal WindowsWebcamCapture(Func<CancellationToken, Task<TakenPhoto?>> takePhoto, ILogger<WindowsWebcamCapture> logger)
    {
        _takePhoto = takePhoto;
        _logger = logger;
    }

    public async Task<CaptureResult> CaptureAsync(CancellationToken ct = default)
    {
        await _oneAtATime.WaitAsync(ct);
        try
        {
            return await CaptureOnceAsync(ct);
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    public void Dispose() => _oneAtATime.Dispose();

    private async Task<CaptureResult> CaptureOnceAsync(CancellationToken ct)
    {
        try
        {
            TakenPhoto? photo = await _takePhoto(ct);

            if (photo is null)
            {
                _logger.LogWarning("No camera found");
                return CaptureResult.Failed("No camera found");
            }

            _logger.LogInformation("Photo captured ({SizeKb:0} KB) from {Camera}", photo.Jpeg.Length / 1024.0, photo.Camera);
            return CaptureResult.Succeeded(photo.Jpeg);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (UnauthorizedAccessException)
        {
            _logger.LogWarning("Camera access denied by Windows privacy settings");
            return CaptureResult.Failed("Camera access denied. Check Settings > Privacy & security > Camera > Let desktop apps access your camera.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Webcam capture failed");
            return CaptureResult.Failed($"Camera error: {ex.Message}");
        }
    }

    // Only talks to the camera: takes one JPEG photo with the first camera, or returns null when there is none.
    // Checked by hand with a wrong PIN on the lock screen.
    [ExcludeFromCodeCoverage]
    private static async Task<TakenPhoto?> TakePhotoAsync(CancellationToken ct)
    {
        DeviceInformationCollection cameras = await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture).AsTask(ct);

        if (cameras.Count == 0)
            return null;

        var settings = new MediaCaptureInitializationSettings
        {
            VideoDeviceId = cameras[0].Id,
            StreamingCaptureMode = StreamingCaptureMode.Video
        };

        using var mediaCapture = new MediaCapture();
        await mediaCapture.InitializeAsync(settings).AsTask(ct);

        using var stream = new InMemoryRandomAccessStream();
        await mediaCapture.CapturePhotoToStreamAsync(ImageEncodingProperties.CreateJpeg(), stream).AsTask(ct);

        byte[] jpeg = new byte[stream.Size];
        using (var reader = new DataReader(stream.GetInputStreamAt(0)))
        {
            await reader.LoadAsync((uint)stream.Size).AsTask(ct);
            reader.ReadBytes(jpeg);
        }

        return new TakenPhoto(jpeg, cameras[0].Name);
    }
}