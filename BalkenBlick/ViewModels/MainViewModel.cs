using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using BalkenBlick.Models;
using BalkenBlick.Services.Camera;
using BalkenBlick.Services.Camera.Interfaces;
using BalkenBlick.Services.Settings;
using BalkenBlick.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using BalkenBlick.Services;
using System.Runtime.InteropServices.ObjectiveC;
using System.Threading.Tasks;

namespace BalkenBlick.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    //======================================================
    // Services
    //======================================================
    private readonly IEventService _eventService;
    private readonly IAppSettingsService _appSettingsService;
    private readonly ILogService _logService;
    //======================================================
    // Athletenverwaltung ViewModel zum Binden an die UI über AthleteVm
    //======================================================
    [ObservableProperty]
    private AthleteManagementViewModel _athleteVm;
    [ObservableProperty]
    private CameraViewModel _cameraVm;
    //======================================================
    // Event / Event Settings ViewModel zum Binden an die UI über EventSettingsVm
    //======================================================
    [ObservableProperty]
    private EventSettingsViewModel _eventSettingsVm;
    //======================================================
    // Camera Recording ViewModel zum Binden an die UI über CameraRecordingVm, wird erst erstellt, wenn eine Kamera ausgewählt wurde
    //======================================================
    [ObservableProperty]
    private CameraRecordingViewModel? _cameraRecordingVm;
    //======================================================
    // Kamera & Display Services 
    //======================================================
    public IFrameDisplayService CameraDisplayService { get; }

    [ObservableProperty]
    private int? _activeCameraIndex;

    [ObservableProperty]
    private CameraDeviceInfo? _activeCameraDetails;

    [ObservableProperty]
    private string? _activeCameraDisplay = "Keine Kamera ausgewählt.";

    private readonly Func<CameraDeviceInfo, ICameraPipelineService> _pipelineFactory;
    private readonly IMkvPlaybackService _playbackService;
    //======================================================
    //Konstruktor
    //======================================================
    public MainViewModel(
        EventSettingsViewModel eventSettingsVm,
        IFrameDisplayService cameraDisplayService,
        IMkvPlaybackService mkvPlaybackService,
        IEventService eventService,
        Func<CameraDeviceInfo, ICameraPipelineService> pipelineFactory,
        CameraViewModel cameraViewModel,
        AthleteManagementViewModel athleteManagementViewModel,
        IAppSettingsService appSettingsService,
        ILogService logService)
    {
        _playbackService = mkvPlaybackService;
        _eventService = eventService;
        CameraDisplayService = cameraDisplayService;
        _eventSettingsVm = eventSettingsVm;
        _pipelineFactory = pipelineFactory;

        _cameraVm = cameraViewModel;
        _athleteVm = athleteManagementViewModel;
        _appSettingsService = appSettingsService;
        _logService = logService;

    }

    partial void OnActiveCameraDetailsChanged(CameraDeviceInfo? value)
    {
        // Sobald sich die Kamera ändert (oder eine ausgewählt wird), 
        // können wir das CameraRecordingVm sicher (neu) erstellen:
        if (value != null)
        {
            CameraRecordingVm?.Dispose();

            var pipelineService = _pipelineFactory(value);
            /*
            // Alle benötigten Services sauber übergeben:
            CameraRecordingVm = new CameraRecordingViewModel(
                pipelineService,
                _playbackService,
                CameraDisplayService,
                _eventService
            );*/

            OnPropertyChanged(nameof(CameraRecordingVm));
        }
    }

    //Event Logik
    void OnEventCurrentEventChanged(object? sender, EventArgs e)
    {
        if (_eventService.HasEventContext)
        {
            _logService.LogAsync($"Current Event changed to: {_eventService.CurrentEvent?.EventName}");

        }
        else
        {
            _logService.LogAsync("Current Event closed.");
        }
    }

    //======================================================
    //Kamera Auswahl und Settings
    //======================================================
    [RelayCommand]
    private void OpenCameraSelector()
    {
        var popupViewModel = new CameraSelectorViewModel();

        var popupWindow = new CameraSelectorWindow
        {
            DataContext = popupViewModel
        };

        popupViewModel.CameraSelectedAction = (selectedCameraInfo) =>
        {
            if (selectedCameraInfo != null)
            {
                ActiveCameraDetails = selectedCameraInfo;
                ActiveCameraIndex = selectedCameraInfo.Index;
                ActiveCameraDisplay = selectedCameraInfo.DisplayName;
            }
            popupWindow.Close();
        };

        popupViewModel.CloseAction = () => popupWindow.Close();

        popupWindow.Show();
    }

    [RelayCommand]
    private void OpenCameraSettings()
    {
        if (ActiveCameraDetails == null)
        {
            // Optional: Verhindern, wenn noch keine Kamera gewählt wurde
            return;
        }

        var settingsViewModel = new CameraSettingsViewModel(ActiveCameraDetails, _logService, _appSettingsService);

        var settingsWindow = new CameraSettingsWindow
        {
            DataContext = settingsViewModel
        };

        settingsViewModel.SettingsAppliedAction = (updatedCameraInfo) =>
        {
            if (updatedCameraInfo != null)
            {
                ActiveCameraDetails = updatedCameraInfo;
                ActiveCameraIndex = updatedCameraInfo.Index;
                ActiveCameraDisplay = updatedCameraInfo.DisplayName;
            }
            settingsWindow.Close();
        };

        settingsViewModel.CloseAction = () => settingsWindow.Close();

        settingsWindow.Show();
    }

    //======================================================
    //Camera-Preview-Logik
    //======================================================
    [ObservableProperty]
    private CameraPreviewViewModel? _cameraPreviewVm;

    [ObservableProperty]
    private bool _isPreviewActive;

    // Wird automatisch vom Community Toolkit aufgerufen, wenn IsPreviewActive sich ändert
    partial void OnIsPreviewActiveChanged(bool value)
    {
        if (value && ActiveCameraDetails != null)
        {
            // AN: Neues ViewModel erzeugen und den zentralen Service übergeben
            CameraPreviewVm = new CameraPreviewViewModel(
                cameraIndex: Convert.ToInt32(ActiveCameraIndex),
                width: Convert.ToInt32(ActiveCameraDetails.Width),
                height: Convert.ToInt32(ActiveCameraDetails.Height),
                fps: Convert.ToInt32(ActiveCameraDetails.Fps),
                cameraDisplayService: CameraDisplayService // <-- Hier den Service übergeben!
            );
        }
        else
        {
            // AUS: ViewModel zerstören und Kamera freigeben ("Killen")
            CameraPreviewVm?.Dispose();
            CameraPreviewVm = null;

            // WICHTIG: Dem Service Bescheid geben, damit das UI-Bild auf schwarz/leer springt
            // CameraDisplayService.UpdateUiFrame(null);
        }
    }
}
