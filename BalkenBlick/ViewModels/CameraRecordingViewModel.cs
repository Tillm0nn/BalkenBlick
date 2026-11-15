using BalkenBlick.Camera;
using BalkenBlick.Camera.Interfaces;
using BalkenBlick.Models;
using BalkenBlick.Services.Camera;
using BalkenBlick.Services.Camera.Interfaces;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenCvSharp;
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Input;
using BalkenBlick.Services;
using Avalonia.Media.Imaging;

namespace BalkenBlick.ViewModels
{
    public partial class CameraRecordingViewModel : ObservableObject, IDisposable
    {
        private readonly ICameraPipelineService _pipelineService;
        private readonly IMkvPlaybackService _playbackService;
        private readonly IFrameDisplayService _frameDisplayService;
        private readonly IEventService _eventService;

        // Schutz-Flag, um Schleifen beim automatischen Verschieben des Sliders zu verhindern
        private bool _isProgrammaticChange = false;


        [ObservableProperty]
        private bool _isRecording;

        [ObservableProperty]
        private bool _isFollowTail;

        [ObservableProperty]
        private Bitmap? _UiBitmap;

        // --- Timeline / Slider Propertys ---
        [ObservableProperty]
        private double _timelineMaximum;
        [ObservableProperty]
        private double _currentTimelinePosition;
        // -----------------------------------

        public CameraRecordingViewModel(
            ICameraPipelineService pipelineService,
            IMkvPlaybackService playbackService,
            IFrameDisplayService cameraDisplayService,
            IEventService eventService)
        {
            _pipelineService = pipelineService;
            _playbackService = playbackService;
            _frameDisplayService = cameraDisplayService;
            _eventService = eventService;

            _pipelineService.MotionDetected += OnMotionDetected;
        }

        public void DisplayFrame(Mat? frame)
        {
            if (frame == null || frame.Empty())
            {
                UiBitmap?.Dispose(); // Altes Frame freigeben
                UiBitmap = (Bitmap?)null;
                return;
            }

            // Konvertierung von Mat zu Avalonia-Bitmap direkt hier gekapselt
            using var memStream = new MemoryStream(frame.ToBytes());
            var bitmap = new Bitmap(memStream);

            UiBitmap?.Dispose(); // Altes Frame freigeben
            UiBitmap = bitmap;
        }

        private void OnMotionDetected(object? sender, MotionFrameItem e)
        {
            // Timeline aktualisieren (maximale Anzahl an Bewegungs-Frames), 
            // damit der Slider-Bereich immer aktuell bleibt, auch wenn Follow Tail aus ist.
            var sortedFrames = _pipelineService.GetSortedGlobalFrameNumbers();
            TimelineMaximum = Math.Max(0, sortedFrames.Count - 1);

            // Prüfen, ob Follow Tail aktiv ist
            if (IsFollowTail)
            {
                // Nur wenn Follow Tail an ist: UI mit dem neuesten Bewegungs-Frame versorgen
                _frameDisplayService.UpdateFrame(e.Frame);

                // Slider automatisch auf das neueste Event schieben
                _isProgrammaticChange = true;
                CurrentTimelinePosition = TimelineMaximum;
                _isProgrammaticChange = false;
            }
            // Wenn IsFollowTail == false ist, passiert hier gar nichts. 
            // Der User kann in Ruhe in der Vergangenheit scrollen, ohne dass ihn das Live-Geschehen stört.
        }

        /// <summary>
        /// Bewegt den Timeline-Index um n Frames vor oder zurück (für das Mausrad).
        /// </summary>
        public void StepFrames(int delta)
        {
            double newPosition = Math.Clamp(CurrentTimelinePosition + delta, 0, TimelineMaximum);
            CurrentTimelinePosition = newPosition;
        }

        [RelayCommand]
        public void ScrubToPosition(double sliderValue)
        {
            int mkvIndex = (int)sliderValue;
            var sortedFrames = _pipelineService.GetSortedGlobalFrameNumbers();

            if (mkvIndex < 0 || mkvIndex >= sortedFrames.Count) return;

            long targetGlobalFrame = sortedFrames[mkvIndex];
            string mkvPath = Path.Combine(_eventService.CurrentEvent?.EventPath ?? string.Empty, "frames.mkv");

            using var frame = _playbackService.GetFrame(
                targetGlobalFrame,
                mkvPath,
                _pipelineService.FrameIndexMap,
                _pipelineService.FrameProvider.GetBufferedItems()
            );

            // WICHTIG: Nur aktualisieren, wenn wir auch wirklich ein gültiges Frame erhalten haben!
            if (frame != null && !frame.Empty())
            {
                _frameDisplayService.UpdateFrame(frame);
            }
        }


        // Wird vom Community Toolkit MVVM automatisch aufgerufen, wenn sich der Slider-Wert ändert!
        partial void OnCurrentTimelinePositionChanged(double value)
        {
            // Wenn die Änderung vom Code (Live-Modus) kam, NICHT von der Festplatte laden!
            if (_isProgrammaticChange) return;

            // Sobald der User manuell scrollt/scrubbt, Follow Tail automatisch ausschalten,
            // damit die Ansicht in der Vergangenheit stehen bleibt und nicht zum Live-Bild springt.
            IsFollowTail = false;

            // Ansonsten hat der User den Slider manuell bewegt ->  Hole Frame vom Display Service                                Lade von der MKV/RAM /
            //ScrubToPosition(value);
        }

        /// <summary>
        /// Wird aufgerufen, wenn sich der Zustand von IsRecording (durch den ToggleButton) ändert.
        /// </summary>
        partial void OnIsRecordingChanged(bool value)
        {
            // Dem Pipeline-Service direkt mitteilen, ob aufgenommen werden soll
            _pipelineService.SetRecordingEnabled(value);

            if (value)
            {
                // Falls die Pipeline beim Event-Start noch gar nicht lief, einmalig starten
                if (!_pipelineService.IsRunning)
                {
                    _pipelineService.Start();
                    IsFollowTail = true;
                }
            }
            else
            {
                // Pipeline läuft im Hintergrund weiter (Liefert Live-Bilder/Vorschau), 
                // schreibt aber keine Frames mehr in die MKV.
            }
        }

        public void Dispose()
        {
            if (_pipelineService != null)
            {
                _pipelineService.MotionDetected -= OnMotionDetected;
            }
            _pipelineService?.Dispose();
        }
    }
}