using BalkenBlick.Models;
using OpenCvSharp;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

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
            Debug.WriteLine("[MkvWriterService] Service wurde instanziiert.");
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
                // Erwünscht beim Abbrechen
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

            // Pfad aus den EventSettings abrufen (passe den Property-Namen an, falls er in deiner EventSettings.cs anders heißt, z.B. FilePath)
            string? filePath = _eventSettings.EventPath;

            if (string.IsNullOrWhiteSpace(filePath))
            {
                filePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "recordings", $"video_{DateTime.Now:yyyyMMdd_HHmmss}.mkv");
                Debug.WriteLine($"[MkvWriterService] EventPath war leer. Fallback-Pfad generiert: {filePath}");
            }
            else
            {
                // Prüfen, ob der EventPath ein Ordner ist oder keine Dateiendung besitzt (.mkv/.avi etc.)
                if (!Path.HasExtension(filePath))
                {
                    // Wenn es ein reiner Ordnerpfad ist, generieren wir einen Dateinamen darin
                    Directory.CreateDirectory(filePath); // Ordner direkt erstellen
                    filePath = Path.Combine(filePath, $"video_{DateTime.Now:yyyyMMdd_HHmmss}.mkv");
                    Debug.WriteLine($"[MkvWriterService] EventPath war ein Verzeichnis. Vollständiger Dateipfad erstellt: {filePath}");
                }
                else
                {
                    Debug.WriteLine($"[MkvWriterService] Verwende EventPath: {filePath}");
                }
            }

            // Sicherstellen, dass das übergeordnete Zielverzeichnis existiert
            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
                Debug.WriteLine($"[MkvWriterService] Zielverzeichnis erstellt: {directory}");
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
                        // Debug.WriteLine("[MkvWriterService] Keine Frames im Puffer, warte..."); // Optional, kann Log fluten
                        await Task.Delay(20, cancellationToken);
                        continue;
                    }

                    Debug.WriteLine($"[MkvWriterService] {items.Count} Frames aus dem Puffer erhalten.");

                    // VideoWriter beim ersten verfügbaren Frame initialisieren (Größenermittlung)
                    if (!isInitialized)
                    {
                        var firstFrame = items[0].Frame;
                        if (firstFrame.Empty())
                        {
                            Debug.WriteLine("[MkvWriterService] Erster Frame war leer. Überspringe Initialisierung für diesen Durchlauf.");
                            foreach (var item in items) { item.Frame.Dispose(); }
                            await Task.Delay(10, cancellationToken);
                            continue;
                        }

                        var frameSize = new Size(firstFrame.Width, firstFrame.Height);
                        Debug.WriteLine($"[MkvWriterService] Initialisiere VideoWriter mit Auflösung: {frameSize.Width}x{frameSize.Height}, FPS: {fps}");

                        // FourCC für MKV (X264 oder H264 wird meistens unterstützt)
                        int fourcc = VideoWriter.FourCC('X', '2', '6', '4');

                        videoWriter = new VideoWriter(filePath, fourcc, fps, frameSize, isColor: true);

                        // Fallback auf MJPG, falls der Codec auf dem System nicht verfügbar ist
                        if (!videoWriter.IsOpened())
                        {
                            Debug.WriteLine("[MkvWriterService] X264 Codec fehlgeschlagen. Versuche Fallback auf MJPG...");
                            fourcc = VideoWriter.FourCC('M', 'J', 'P', 'G');
                            videoWriter.Open(filePath, fourcc, fps, frameSize, isColor: true);

                            if (!videoWriter.IsOpened())
                            {
                                Debug.WriteLine("[MkvWriterService] FEHLER: Konnte VideoWriter weder mit X264 noch mit MJPG öffnen!");
                            }
                            else
                            {
                                Debug.WriteLine("[MkvWriterService] VideoWriter erfolgreich mit MJPG-Codec geöffnet.");
                            }
                        }
                        else
                        {
                            Debug.WriteLine("[MkvWriterService] VideoWriter erfolgreich mit X264-Codec geöffnet.");
                        }

                        isInitialized = true;
                    }

                    // Frames in die Videodatei schreiben und Speicher direkt freigeben
                    int writtenCount = 0;
                    foreach (var item in items)
                    {
                        if (videoWriter != null && videoWriter.IsOpened() && !item.Frame.Empty())
                        {
                            videoWriter.Write(item.Frame);
                            writtenCount++;
                        }
                        item.Frame.Dispose(); // Wichtig gegen Memory Leaks
                    }
                    Debug.WriteLine($"[MkvWriterService] {writtenCount} Frames erfolgreich in den VideoWriter geschrieben.");

                    // Kurze Pause, um die CPU-Last zu optimieren
                    await Task.Delay(20, cancellationToken);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Debug.WriteLine($"[MkvWriterService] FEHLER in WriteLoopAsync: {ex.Message}\nStacktrace: {ex.StackTrace}");
                // Hier ggf. Logging einfügen
            }
            finally
            {
                Debug.WriteLine("[MkvWriterService] Räume VideoWriter auf (Release & Dispose)...");
                videoWriter?.Release();
                videoWriter?.Dispose();
                Debug.WriteLine("[MkvWriterService] WriteLoopAsync beendet.");
            }
        }

        private bool istInitializedHelper(bool value) => value;

        public void Dispose()
        {
            if (_disposed) return;

            Debug.WriteLine("[MkvWriterService] Dispose() aufgerufen.");
            StopAsync().GetAwaiter().GetResult();
            _disposed = true;
            Debug.WriteLine("[MkvWriterService] Dispose() abgeschlossen.");
        }
    }
}