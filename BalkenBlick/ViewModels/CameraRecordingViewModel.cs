using BalkenBlick.Camera;
using BalkenBlick.Camera.Interfaces;
using BalkenBlick.Models;
using BalkenBlick.Services.Camera.Interfaces;
using BalkenBlick.Services.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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

        [ObservableProperty]
        private bool _isRecording;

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
        }

        /// <summary>
        /// Wird aufgerufen, wenn sich der Zustand von IsRecording (durch den ToggleButton) ändert.
        /// </summary>
        partial void OnIsRecordingChanged(bool value)
        {
            // Führe den Start/Stopp asynchron aus, um die UI nicht zu blockieren
            _ = Task.Run(async () =>
            {
                if (value)
                {
                    // Wenn der Button gedrückt/aktiv ist -> Pipeline starten
                    if (!_pipelineService.IsRunning)
                    {
                        _pipelineService.Start();
                    }
                }
                else
                {
                    // Wenn nicht gedrückt -> Pipeline stoppen
                    if (_pipelineService.IsRunning)
                    {
                        await _pipelineService.StopAsync();
                    }
                }
            });
        }

        public void Dispose()
        {
            _pipelineService?.Dispose();
        }

        [RelayCommand]
        public void ScrubToFrame(long targetFrameNumber)
        {
            string mkvPath = Path.Combine(_eventSettingsService.CurrentEvent?.EventPath ?? string.Empty, "frames.mkv");

            using var frame = _playbackService.GetFrame(
                targetFrameNumber,
                mkvPath,
                _pipelineService.FrameIndexMap,
                _pipelineService.FrameProvider.GetBufferedItems()
            );

            _cameraDisplayService.UpdateFrame(frame);
        }
    }
}