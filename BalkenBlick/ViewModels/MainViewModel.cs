using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using BalkenBlick.Models;
using BalkenBlick.Services.Camera;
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
    private readonly ICameraService _cameraService;
    //======================================================
    // Athletenverwaltung ViewModel zum Binden an die UI über AthleteVm
    //======================================================
    [ObservableProperty]
    private AthleteViewModel _athleteVm;
    [ObservableProperty]
    private CameraViewModel _cameraVm;
    //======================================================
    // Event / Event Settings ViewModel zum Binden an die UI über EventSettingsVm
    //======================================================
    [ObservableProperty]
    private EventSettingsViewModel _eventSettingsVm;



    private readonly IDialogService _dialogService;
    private readonly Func<CameraSelectorViewModel> _cameraSelectorVmFactory;
    private readonly Func<CameraSettingsViewModel> _cameraSettingsVmFactory;
    //======================================================
    //Konstruktor
    //======================================================
    public MainViewModel(
        EventSettingsViewModel eventSettingsVm,
        IEventService eventService,
        CameraViewModel cameraViewModel,
        AthleteViewModel athleteManagementViewModel,
        IAppSettingsService appSettingsService,
        ILogService logService,
        ICameraService cameraService,
        IDialogService dialogService,
        Func<CameraSelectorViewModel> cameraSelectorViewModelFactory,
        Func<CameraSettingsViewModel> cameraSettingsViewModelFactory)
    {
        _eventService = eventService;
        _eventSettingsVm = eventSettingsVm;

        _cameraVm = cameraViewModel;
        _athleteVm = athleteManagementViewModel;
        _appSettingsService = appSettingsService;
        _logService = logService;
        _cameraService = cameraService;
        _dialogService = dialogService;
        _cameraSelectorVmFactory = cameraSelectorViewModelFactory;
        _cameraSettingsVmFactory = cameraSettingsViewModelFactory;

        _eventService.CurrentEventChanged += OnCurrentEventChanged;
    }

    //Event Logik
    void OnCurrentEventChanged(object? sender, EventArgs e)
    {
        CameraVm.IsPreview = false;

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
    private async Task OpenCameraSelectorAsync()
    {
        var popupViewModel = _cameraSelectorVmFactory();

        await _dialogService.ShowDialogAsync(
            popupViewModel,
            bindClose: close => popupViewModel.CloseAction = close);
    }

    [RelayCommand]
    private async Task OpenCameraSettings()
    {
        if (_cameraService.ActiveCamera == null)
        {
            return;
        }

        var popupViewModel = _cameraSettingsVmFactory();

        await _dialogService.ShowDialogAsync(
            popupViewModel,
            bindClose: close => popupViewModel.CloseAction = close);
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
        /*if (value && ActiveCameraDetails != null)
        {
            // AN: Neues ViewModel erzeugen und den zentralen Service übergeben
            CameraPreviewVm = new CameraPreviewViewModel(
                cameraIndex: Convert.ToInt32(ActiveCameraIndex),
                width: Convert.ToInt32(ActiveCameraDetails.Width),
                height: Convert.ToInt32(ActiveCameraDetails.Height),
                fps: Convert.ToInt32(ActiveCameraDetails.Fps)
            );
        }
        else
        {
            // AUS: ViewModel zerstören und Kamera freigeben ("Killen")
            CameraPreviewVm?.Dispose();
            CameraPreviewVm = null;

            // WICHTIG: Dem Service Bescheid geben, damit das UI-Bild auf schwarz/leer springt
            // CameraDisplayService.UpdateUiFrame(null);
        }*/
    }
}
