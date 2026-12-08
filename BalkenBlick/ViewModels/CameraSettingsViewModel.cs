using BalkenBlick.Models;
using BalkenBlick.Persistence;
using BalkenBlick.Services;
using BalkenBlick.Services.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace BalkenBlick.ViewModels;

public partial class CameraSettingsViewModel : ViewModelBase
{
    private readonly ILogService _logService;
    private readonly IAppSettingsService _appSettingsService;
    private readonly ICameraService _cameraService;
    
    public Action? CloseAction { get; set; }

    [ObservableProperty]
    private CameraDeviceModel? _currentCamera;
    [ObservableProperty]
    private string _codec = "MJPG";

    // Hilfsklasse / Record für die Auflösungs-Auswahl im Dropdown
    public record ResolutionOption(string Label, int Width, int Height);

    // Feste, gängige Auflösungen zur Auswahl
    public ObservableCollection<ResolutionOption> AvailableResolutions { get; } = new()
    {
        new("4K UHD (3840x2160)", 3840, 2160),
        new("2K QHD (2560x1440)", 2560, 1440),
        new("Full HD (1920x1080)", 1920, 1080),
        new("HD (1280x720)", 1280, 720),
        new("qHD (960x540)", 960, 540),
        new("SVGA (800x600)", 800, 600),
        new("VGA (640x480)", 640, 480),
        new("QVGA (320x240)", 320, 240)
    };

    [ObservableProperty]
    private ResolutionOption? selectedResolution;

    // Feste FPS-Optionen zur Auswahl
    public ObservableCollection<double> AvailableFpsOptions { get; } = [30.0, 60.0, 120.0, 240.0];

    [ObservableProperty]
    private double selectedFps = 30.0;

    [ObservableProperty]
    private AppSettingsModel _uiSettings;

    public CameraSettingsViewModel(
        ILogService logService, 
        IAppSettingsService appSettingsService,
        ICameraService cameraService)
    {
        //CurrentCamera = cameraDeviceInfo;
        _logService = logService;
        _appSettingsService = appSettingsService;
        _cameraService = cameraService;

        CurrentCamera = _cameraService.ActiveCamera;

        UiSettings = _appSettingsService.CurrentSettings;

        if (CurrentCamera != null)
        {
            // Vorbelegen mit den aktuellen Werten der Kamera
            SelectedResolution = AvailableResolutions
                .FirstOrDefault(r => r.Width == _appSettingsService.CurrentSettings.Width && r.Height == _appSettingsService.CurrentSettings.Height)
                ?? AvailableResolutions.FirstOrDefault(r => r.Width == 640 && r.Height == 480);

            SelectedFps = AvailableFpsOptions.Contains(_appSettingsService.CurrentSettings.Fps)
                ? _appSettingsService.CurrentSettings.Fps
                : 120.0;

            Codec = _appSettingsService.CurrentSettings.Codec;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        CloseAction?.Invoke();
    }

    [RelayCommand]
    private async Task ApplyAsync()
    {
        if (SelectedResolution == null || CurrentCamera == null) return;
        if (UiSettings.LearningRate == 0) UiSettings.LearningRate = -1;

        _cameraService.ChangeCameraSettings(
            SelectedResolution.Height,
            SelectedResolution.Width,
            SelectedFps,
            Codec,
            UiSettings.Exposure);

        await _appSettingsService.SetMotionSettingsAsync(UiSettings.MotionPixelThreshold,
            UiSettings.MotionHistoryFramesCount,
            UiSettings.MotionVarThreshold,
            UiSettings.LearningRate);

        await _appSettingsService.SetPreAndPostRollFramesAsync(UiSettings.PreRollFrames, UiSettings.PostRollFrames);

        CloseAction?.Invoke();
    }
}