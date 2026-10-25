using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using OpenCvSharp;
using BalkenBlick.Models;

namespace BalkenBlick.Services
{
    public class MkvWriterService : IDisposable
    {
        private readonly FrameProvider _frameProvider;
        private readonly EventSettingsModel _eventSettings;

        private CancellationTokenSource? _cts;
        private Task? _writeTask;
        private bool _disposed;

        public bool IsRunning => _writeTask != null && !_writeTask.IsCompleted;

        public MkvWriterService(FrameProvider frameProvider, EventSettingsModel eventSettings)
        {
            _frameProvider = frameProvider ?? throw new ArgumentNullException(nameof(frameProvider));
            _eventSettings = eventSettings ?? throw new ArgumentNullException(nameof(eventSettings));
        }

        /// <summary>
        /// Startet den Hintergrund-Task zum Schreiben der Videodatei.
        /// </summary>
        public void Start()
        {
            if (IsRunning) return;

            _cts = new CancellationTokenSource();
            _writeTask = Task.Run(() => WriteLoopAsync(_cts.Token), _cts.Token);
        }

        /// <summary>
        /// Stoppt den Service und gibt die Ressourcen des VideoWriters frei.
        /// </summary>
        public async Task StopAsync()
        {
            if (!IsRunning) return;

            _cts?.Cancel();

            try
            {
                if (_writeTask != null)
                {
                    await _writeTask;
                }
            }
            catch (OperationCanceledException)
            {
                // Erwünscht beim Abbrechen
            }
            finally
            {
                _cts?.Dispose();
                _cts = null;
                _writeTask = null;
            }
        }

        private async Task WriteLoopAsync(CancellationToken cancellationToken)
        {
            VideoWriter? videoWriter = null;

            // Pfad aus den EventSettings abrufen (passe den Property-Namen an, falls er in deiner EventSettings.cs anders heißt, z.B. FilePath)
            string? filePath = _eventSettings.EventPath;

            if (string.IsNullOrWhiteSpace(filePath))
            {
                filePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "recordings", $"video_{DateTime.Now:yyyyMMdd_HHmmss}.mkv");
            }

            // Sicherstellen, dass das Zielverzeichnis existiert
            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            int fps = 30; // Kann bei Bedarf an die Kamera-Framerate angepasst werden
            bool isInitialized = istInitializedHelper(false); // Lokaler Status

            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    var items = _frameProvider.GetBufferedItems();
                    if (items.Count == 0)
                    {
                        await Task.Delay(20, cancellationToken);
                        continue;
                    }

                    // VideoWriter beim ersten verfügbaren Frame initialisieren (Größenermittlung)
                    if (!isInitialized)
                    {
                        var firstFrame = items[0].Frame;
                        if (firstFrame.Empty())
                        {
                            foreach (var item in items) { item.Frame.Dispose(); }
                            await Task.Delay(10, cancellationToken);
                            continue;
                        }

                        var frameSize = new Size(firstFrame.Width, firstFrame.Height);

                        // FourCC für MKV (X264 oder H264 wird meistens unterstützt)
                        int fourcc = VideoWriter.FourCC('X', '2', '6', '4');

                        videoWriter = new VideoWriter(filePath, fourcc, fps, frameSize, isColor: true);

                        // Fallback auf MJPG, falls der Codec auf dem System nicht verfügbar ist
                        if (!videoWriter.IsOpened())
                        {
                            fourcc = VideoWriter.FourCC('M', 'J', 'P', 'G');
                            videoWriter.Open(filePath, fourcc, fps, frameSize, isColor: true);
                        }

                        isInitialized = true;
                    }

                    // Frames in die Videodatei schreiben und Speicher direkt freigeben
                    foreach (var item in items)
                    {
                        if (videoWriter != null && videoWriter.IsOpened() && !item.Frame.Empty())
                        {
                            videoWriter.Write(item.Frame);
                        }
                        item.Frame.Dispose(); // Wichtig gegen Memory Leaks
                    }

                    // Kurze Pause, um die CPU-Last zu optimieren
                    await Task.Delay(20, cancellationToken);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Hier ggf. Logging einfügen
            }
            finally
            {
                videoWriter?.Release();
                videoWriter?.Dispose();
            }
        }

        private bool istInitializedHelper(bool value) => value;

        public void Dispose()
        {
            if (_disposed) return;

            StopAsync().GetAwaiter().GetResult();
            _disposed = true;
        }
    }
}