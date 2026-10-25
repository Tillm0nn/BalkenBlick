using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using OpenCvSharp;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace BalkenBlick.ViewModels;

public partial class CameraPreviewViewModel : ObservableObject, IDisposable
{
    private VideoCapture? _capture;
    private CancellationTokenSource? _cts;

    [ObservableProperty]
    private Bitmap? _cameraFrame;

    
    public CameraPreviewViewModel(int cameraIndex, int width, int height, int fps)
    {
        _cts = new CancellationTokenSource();

        Task.Run(async () =>
        {
            System.Diagnostics.Debug.WriteLine("=== Task gestartet ===");
            try
            {
                // Versuch, die Kamera zu initialisieren
                System.Diagnostics.Debug.WriteLine($"Versuche Kamera {cameraIndex} zu öffnen...");

                var api = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? VideoCaptureAPIs.DSHOW : VideoCaptureAPIs.ANY;

                _capture = new VideoCapture(cameraIndex, api);

                _capture.Set(VideoCaptureProperties.FourCC, VideoWriter.FourCC('M', 'J', 'P', 'G'));

                _capture.Set(VideoCaptureProperties.FrameWidth, width);
                _capture.Set(VideoCaptureProperties.FrameHeight, height);
                _capture.Set(VideoCaptureProperties.Fps, fps);

                System.Diagnostics.Debug.WriteLine($"IsOpened: {_capture.IsOpened()}");
                System.Diagnostics.Debug.WriteLine($"Res: ({_capture.FrameWidth} x {_capture.FrameHeight}) FPS: {_capture.Fps} Frame Count: {_capture.FrameCount})");

                if (!_capture.IsOpened()) return;

                using var mat = new Mat();

                var lastUiUpdate = DateTime.MinValue;
                var uiInterval = TimeSpan.FromMilliseconds(100); // Update UI every 100ms = 10 FPS

                while (_cts is { IsCancellationRequested: false })
                {
                    if (!_capture.Read(mat) || mat.Empty())
                    {
                        await Task.Delay(5, _cts.Token);
                        continue;
                    }

                    var now = DateTime.Now;
                    if (now - lastUiUpdate >= uiInterval)
                    {
                        lastUiUpdate = now;

                        // Bild für das UI konvertieren
                        byte[] bytes = mat.ToBytes(".jpg");

                        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                        {
                            using var stream = new MemoryStream(bytes);
                            var bitmap = new Bitmap(stream);

                            CameraFrame?.Dispose();
                            CameraFrame = bitmap;
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Kamera-Fehler: {ex.Message}");
            }
        });
    }

    
    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            CameraFrame?.Dispose();
            CameraFrame = null;
        });
    }
}