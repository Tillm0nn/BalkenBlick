using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using BalkenBlick.Models;
using BalkenBlick.Services.Camera.Interfaces;
using BalkenBlick.Services.Settings;
using BalkenBlick.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;

namespace BalkenBlick.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    //======================================================
    //AppSettings Service, um globale Einstellungen zu verwalten
    //======================================================
    private readonly IAppSettingsService _appSettingsService;
    //======================================================
    // Athletenverwaltung ViewModel zum Binden an die UI über AthleteVm
    //======================================================
    [ObservableProperty]
    private AthleteManagementViewModel _athleteVm = new();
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
    public ICameraDisplayService CameraDisplayService { get; }

    [ObservableProperty]
    private int? _activeCameraIndex;

    [ObservableProperty]
    private CameraDeviceInfo? _activeCameraDetails;

    [ObservableProperty]
    private string? _activeCameraDisplay = "Keine Kamera ausgewählt.";

    private readonly Func<CameraDeviceInfo, EventSettingsModel, ICameraPipelineService> _pipelineFactory;
    //======================================================
    //Konstruktor
    //======================================================
    public MainViewModel(
        EventSettingsViewModel eventSettingsVm,
        IAppSettingsService appSettingsService,
        ICameraDisplayService cameraDisplayService,
        Func<CameraDeviceInfo, EventSettingsModel, ICameraPipelineService> pipelineFactory)
    {
        _appSettingsService = appSettingsService;
        // Einstellungen direkt beim App-Start asynchron laden
        _appSettingsService.LoadSettingsAsync();

        CameraDisplayService = cameraDisplayService;
        _eventSettingsVm = eventSettingsVm;
        _pipelineFactory = pipelineFactory;
    }

    partial void OnActiveCameraDetailsChanged(CameraDeviceInfo? value)
    {
        // Sobald sich die Kamera ändert (oder eine ausgewählt wird), 
        // können wir das CameraRecordingVm sicher (neu) erstellen:
        if (value != null)
        {
            // Altes Recording-ViewModel sauber aufräumen, falls vorhanden
            CameraRecordingVm?.Dispose();

            // 1. Hole das EventSettingsModel direkt aus deinem EventSettingsVm
            var eventSettingsModel = _eventSettingsVm.EventSettingsModel ?? new EventSettingsModel();

            // 2. Erstelle den Pipeline-Service über die Factory
            var pipelineService = _pipelineFactory(value, eventSettingsModel);

            // 3. Erstelle das CameraRecordingViewModel mit der Kamera und den Event-Einstellungen
            CameraRecordingVm = new CameraRecordingViewModel(pipelineService);

            // 4. UI benachrichtigen, dass sich die Property geändert hat
            OnPropertyChanged(nameof(CameraRecordingVm));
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

        var settingsViewModel = new CameraSettingsViewModel(ActiveCameraDetails, _appSettingsService);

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
            CameraDisplayService.UpdateUiFrame(null);
        }
    }
}
