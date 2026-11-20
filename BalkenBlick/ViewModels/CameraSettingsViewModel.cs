using BalkenBlick.Models;
using BalkenBlick.Persistence;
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

    public AppSettingsModel CurrentAppSettings => _appSettingsService.CurrentSettings;
    
    public Action? CloseAction { get; set; }
    public Action<CameraDeviceModel?>? SettingsAppliedAction { get; set; }

    [ObservableProperty]
    private CameraDeviceModel? currentCamera;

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

    public CameraSettingsViewModel(CameraDeviceModel? cameraDeviceInfo, ILogService logService, IAppSettingsService appSettingsService)
    {
        CurrentCamera = cameraDeviceInfo;
        _logService = logService;
        _appSettingsService = appSettingsService;

        if (CurrentCamera != null)
        {
            // Vorbelegen mit den aktuellen Werten der Kamera
            SelectedResolution = AvailableResolutions
                .FirstOrDefault(r => r.Width == CurrentCamera.Width && r.Height == CurrentCamera.Height)
                ?? AvailableResolutions.FirstOrDefault(r => r.Width == 1920 && r.Height == 1080);

            SelectedFps = AvailableFpsOptions.Contains(CurrentCamera.Fps)
                ? CurrentCamera.Fps
                : 30.0;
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

        // Direktes Übernehmen ohne blockierenden Kamera-Test
        var updatedCamera = new CameraDeviceModel
        {
            Index = CurrentCamera.Index,
            Name = CurrentCamera.Name,
            Width = SelectedResolution.Width,
            Height = SelectedResolution.Height,
            Fps = SelectedFps
        };

        SettingsAppliedAction?.Invoke(updatedCamera);
        CloseAction?.Invoke();
    }
}