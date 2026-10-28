using System;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BalkenBlick.Models;
using BalkenBlick.Services;

namespace BalkenBlick.ViewModels
{
    public partial class CameraRecordingViewModel : ObservableObject, IDisposable
    {
        private readonly CameraPipelineService _pipelineService;


        [ObservableProperty]
        private bool _isRecording;

        public CameraRecordingViewModel(CameraDeviceInfo cameraDetails, EventSettingsModel eventSettings, IAppSettingsService appSettingsService)
        {
            // Pipeline-Service mit den benötigten Parametern initialisieren
            _pipelineService = new CameraPipelineService(cameraDetails, eventSettings, appSettingsService);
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
    }
}