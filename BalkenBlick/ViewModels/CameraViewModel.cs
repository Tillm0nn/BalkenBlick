using Avalonia.Media.Imaging;
using BalkenBlick.Services;
using BalkenBlick.Services.Camera;
using BalkenBlick.Services.Camera.Interfaces;
using CommunityToolkit.Mvvm.ComponentModel;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BalkenBlick.ViewModels
{
    public partial class CameraViewModel : ObservableObject
    {
        private readonly IFramePipelineSerivce _framePipelineSerivce;
        private readonly IDisplayService _displayService; 

        // Schutz-Flag, um Schleifen beim automatischen Verschieben des Sliders zu verhindern
        private bool _isProgrammaticChange = false;
        private CancellationTokenSource? _loadFrameCts;

        [ObservableProperty]
        private WriteableBitmap? _UiBitmap;
        [ObservableProperty]
        private bool _isRecording;
        [ObservableProperty]
        private bool _isFollowTail;

        // --- Timeline / Slider Propertys ---
        [ObservableProperty]
        private double? _timelineMaximum;
        [ObservableProperty]
        private double _currentTimelinePosition;

        public CameraViewModel(
            IFramePipelineSerivce framePipelineSerivce,
            IDisplayService displayService)
        {
            _framePipelineSerivce = framePipelineSerivce;
            _displayService = displayService;

            _displayService.UiUpdateEvent += _displayService_UiUpdateEvent;
        }

        /// <summary>
        /// Wird aufgerufen, wenn sich der Zustand von IsRecording (durch den ToggleButton) ändert.
        /// </summary>
        partial void OnIsRecordingChanged(bool value)
        {
            if (value)
            {
                _framePipelineSerivce.StartAsync();
            }
            else
            {
                // Aufnahme stoppen 
            }
        }

        partial void OnIsFollowTailChanged(bool value)
        {
            _displayService.IsLive = value;
        }

        private void _displayService_UiUpdateEvent(object? sender, UiUpdateModel e)
        {
            if (IsFollowTail)
            {
                UiBitmap?.Dispose();
                UiBitmap = e.UiBitmap;
            }

            _isProgrammaticChange = true;
            TimelineMaximum = (double?)e.FrameNumber;
            _isProgrammaticChange = false;
        }

        partial void OnCurrentTimelinePositionChanged(double value)
        {
            // Wenn die Änderung vom Code (Live-Modus) kam, NICHT von der Festplatte laden!
            if (_isProgrammaticChange) return;

            // Sobald der User manuell scrollt/scrubbt, Follow Tail automatisch ausschalten,
            // damit die Ansicht in der Vergangenheit stehen bleibt und nicht zum Live-Bild springt.
            IsFollowTail = false;

            // Laufenden Ladevorgang vom vorherigen Slider-Schritt sofort abbrechen
            _loadFrameCts?.Cancel();
            _loadFrameCts?.Dispose();
            _loadFrameCts = new CancellationTokenSource();

            // Ansonsten hat der User den Slider manuell bewegt ->  Hole Frame vom Display Service
            _ = LoadFrameAsync((int)value, _loadFrameCts.Token);
        }
        private async Task LoadFrameAsync(int frameIndex, CancellationToken token)
        {
            try
            {
                var newBitmap = await _displayService.GetFrameForIndexAsync(frameIndex, token);

                if (token.IsCancellationRequested)
                {
                    newBitmap?.Dispose();
                    return;
                }

                // Erst das neue Bild zuweisen, DANN das alte freigeben
                var oldBitmap = UiBitmap;
                UiBitmap = newBitmap;
                oldBitmap?.Dispose();
            }
            catch (OperationCanceledException)
            {
                // Gewolltes Abbrechen beim schnellen Ziehen des Sliders -> ignorieren
            }
        }
    }
}
