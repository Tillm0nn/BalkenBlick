using BalkenBlick.Models;
using BalkenBlick.Services.Camera.Interfaces;
using OpenCvSharp;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using BalkenBlick.Services.Settings;

namespace BalkenBlick.Services.Camera
{
    public class MkvWriterService : IMkvWriterService, IDisposable
    {
        private readonly IEventSettingsService _eventSettingsService;
        private readonly BlockingCollection<Mat> _frameQueue = new(new ConcurrentQueue<Mat>());

        private CancellationTokenSource? _cts;
        private Task? _writeTask;
        private bool _disposed;

        public bool IsRunning => _writeTask != null && !_writeTask.IsCompleted;

        public MkvWriterService(IEventSettingsService eventSettingsService)
        {
            _eventSettingsService = eventSettingsService ?? throw new ArgumentNullException(nameof(eventSettingsService));
            Debug.WriteLine("[MkvWriterService] Service wurde instanziiert.");
        }

        /// <summary>
        /// Nimmt ein Frame entgegen und legt es threadsicher in die Schreib-Queue.
        /// </summary>
        public void EnqueueFrame(Mat frame)
        {
            if (frame == null || frame.Empty() || _disposed) return;

            // Klonen, um Race Conditions / doppelte Disposes zu verhindern, 
            // falls das Frame noch im UI/FrameProvider verwendet wird.
            var clone = frame.Clone();

            if (!_frameQueue.TryAdd(clone))
            {
                // Falls das Hinzufügen fehlschlägt, Klon direkt freigeben
                clone.Dispose();
            }
        }

        /// <summary>
        /// Startet den Hintergrund-Task zum Schreiben der Videodatei.
        /// </summary>
        public void Start()
        {
            if (IsRunning)
            {
                Debug.WriteLine("[MkvWriterService] Start() aufgerufen, aber Service läuft bereits.");
                return;
            }

            Debug.WriteLine("[MkvWriterService] Start() wird ausgeführt. Erstelle CancellationTokenSource und starte Task.");
            _cts = new CancellationTokenSource();
            _writeTask = Task.Run(() => WriteLoopAsync(_cts.Token), _cts.Token);
        }

        /// <summary>
        /// Stoppt den Service und gibt die Ressourcen des VideoWriters frei.
        /// </summary>
        public async Task StopAsync()
        {
            if (!IsRunning)
            {
                Debug.WriteLine("[MkvWriterService] StopAsync() aufgerufen, aber Service läuft nicht.");
                return;
            }

            Debug.WriteLine("[MkvWriterService] StopAsync() aufgerufen. Signalisiere Abbruch...");
            _cts?.Cancel();
            _frameQueue.CompleteAdding(); // Signalisiert dem Konsumenten, dass keine Elemente mehr kommen

            try
            {
                if (_writeTask != null)
                {
                    await _writeTask;
                    Debug.WriteLine("[MkvWriterService] _writeTask erfolgreich beendet.");
                }
            }
            catch (OperationCanceledException)
            {
                Debug.WriteLine("[MkvWriterService] OperationCanceledException beim Warten auf _writeTask abgefangen.");
            }
            finally
            {
                _cts?.Dispose();
                _cts = null;
                _writeTask = null;
                Debug.WriteLine("[MkvWriterService] Ressourcen des Tasks und Tokens freigegeben.");
            }
        }

        private async Task WriteLoopAsync(CancellationToken cancellationToken)
        {
            Debug.WriteLine("[MkvWriterService] WriteLoopAsync gestartet.");
            VideoWriter? videoWriter = null;

            // Direkt aus dem zentralen Service das aktuelle Event und dessen Pfad auslesen
            string? filePath = _eventSettingsService.CurrentEvent?.EventPath;
            filePath = Path.Combine(filePath ?? string.Empty, "frames.mkv");
            Debug.WriteLine($"Frames werden in {filePath} gespeichert!");

            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
                Debug.WriteLine($"[MkvWriterService] Zielverzeichnis erstellt: {directory}");
            }

            int fps = 30;
            bool isInitialized = false;

            try
            {
                // Wartet blockierungsfrei auf neue Elemente in der Queue
                foreach (var frame in _frameQueue.GetConsumingEnumerable(cancellationToken))
                {
                    if (frame.Empty())
                    {
                        frame.Dispose();
                        continue;
                    }

                    // VideoWriter beim ersten Frame initialisieren
                    if (!isInitialized)
                    {
                        var frameSize = new Size(frame.Width, frame.Height);
                        Debug.WriteLine($"[MkvWriterService] Initialisiere VideoWriter mit Auflösung: {frameSize.Width}x{frameSize.Height}, FPS: {fps}");

                        int fourcc = VideoWriter.FourCC('X', '2', '6', '4');
                        videoWriter = new VideoWriter(filePath, fourcc, fps, frameSize, isColor: true);

                        if (!videoWriter.IsOpened())
                        {
                            Debug.WriteLine("[MkvWriterService] X264 Codec fehlgeschlagen. Versuche Fallback auf MJPG...");
                            fourcc = VideoWriter.FourCC('M', 'J', 'P', 'G');
                            videoWriter.Open(filePath, fourcc, fps, frameSize, isColor: true);
                        }

                        isInitialized = true;
                    }

                    // Frame schreiben und sofort aufräumen
                    if (videoWriter != null && videoWriter.IsOpened())
                    {
                        videoWriter.Write(frame);
                    }
                    frame.Dispose();
                }
            }
            catch (OperationCanceledException)
            {
                // Erwünscht beim Beenden
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MkvWriterService] FEHLER in WriteLoopAsync: {ex.Message}\nStacktrace: {ex.StackTrace}");
            }
            finally
            {
                Debug.WriteLine("[MkvWriterService] Räume verbleibende Frames und VideoWriter auf...");

                // Restliche Frames in der Queue freigeben, falls welche übrig sind
                while (_frameQueue.TryTake(out var remainingFrame))
                {
                    remainingFrame?.Dispose();
                }

                videoWriter?.Release();
                videoWriter?.Dispose();
                Debug.WriteLine("[MkvWriterService] WriteLoopAsync beendet.");
            }
        }

        public void Dispose()
        {
            if (_disposed) return;

            Debug.WriteLine("[MkvWriterService] Dispose() aufgerufen.");
            StopAsync().GetAwaiter().GetResult();
            _frameQueue.Dispose();
            _disposed = true;
            Debug.WriteLine("[MkvWriterService] Dispose() abgeschlossen.");
        }
    }
}