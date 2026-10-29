using BalkenBlick.Camera;
using BalkenBlick.Camera.Interfaces;
using BalkenBlick.Models;
using BalkenBlick.Services.Camera;
using BalkenBlick.Services.Camera.Interfaces;
using BalkenBlick.Services.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenCvSharp;
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Input;

namespace BalkenBlick.ViewModels
{
    public partial class CameraRecordingViewModel : ObservableObject, IDisposable
    {
        private readonly ICameraPipelineService _pipelineService;
        private readonly IMkvPlaybackService _playbackService;
        private readonly ICameraDisplayService _cameraDisplayService;
        private readonly IEventSettingsService _eventSettingsService;

        // Schutz-Flag, um Schleifen beim automatischen Verschieben des Sliders zu verhindern
        private bool _isProgrammaticChange = false;

        [ObservableProperty]
        private bool _isRecording;

        [ObservableProperty]
        private bool _isFollowTail;

        // --- Timeline / Slider Propertys ---
        [ObservableProperty]
        private double _timelineMaximum;
        [ObservableProperty]
        private double _currentTimelinePosition;
        // -----------------------------------

        public CameraRecordingViewModel(
            ICameraPipelineService pipelineService,
            IMkvPlaybackService playbackService,
            ICameraDisplayService cameraDisplayService,
            IEventSettingsService eventSettingsService)
        {
            _pipelineService = pipelineService;
            _playbackService = playbackService;
            _cameraDisplayService = cameraDisplayService;
            _eventSettingsService = eventSettingsService;

            _pipelineService.MotionDetected += OnMotionDetected;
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
                _cameraDisplayService.UpdateFrame(e.Frame);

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

            // Hole die echte GlobalFrameNumber über den Index (welcher dem mkvIndex entspricht)
            long targetGlobalFrame = sortedFrames[mkvIndex];

            string mkvPath = Path.Combine(_eventSettingsService.CurrentEvent?.EventPath ?? string.Empty, "frames.mkv");

            // Frame abrufen (prüft intern erst RAM, dann MKV über die IndexMap)[cite: 6]
            using var frame = _playbackService.GetFrame(
                targetGlobalFrame,
                mkvPath,
                _pipelineService.FrameIndexMap,
                _pipelineService.FrameProvider.GetBufferedItems()
            );

            _cameraDisplayService.UpdateFrame(frame);
        }


        // Wird vom Community Toolkit MVVM automatisch aufgerufen, wenn sich der Slider-Wert ändert!
        partial void OnCurrentTimelinePositionChanged(double value)
        {
            // Wenn die Änderung vom Code (Live-Modus) kam, NICHT von der Festplatte laden!
            if (_isProgrammaticChange) return;

            // Sobald der User manuell scrollt/scrubbt, Follow Tail automatisch ausschalten,
            // damit die Ansicht in der Vergangenheit stehen bleibt und nicht zum Live-Bild springt.
            IsFollowTail = false;

            // Ansonsten hat der User den Slider manuell bewegt -> Lade von der MKV/RAM
            ScrubToPosition(value);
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