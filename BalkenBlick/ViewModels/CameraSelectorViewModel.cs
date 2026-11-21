using BalkenBlick.Models;
using BalkenBlick.Services;
using BalkenBlick.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenCvSharp;
using System;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace BalkenBlick.ViewModels;

public partial class CameraSelectorViewModel : ViewModelBase
{
    private readonly ICameraService _cameraService;

    public Action? CloseAction { get; set; }

    [ObservableProperty]
    private ObservableCollection<CameraDeviceModel> cameras = [];

    [ObservableProperty]
    private CameraDeviceModel? selectedCamera;

    [ObservableProperty]
    private bool isScanning = false;

    [RelayCommand]
    private void Cancel()
    {
        // Logik zum Abbrechen der Auswahl
        CloseAction?.Invoke(); // Schließt das Popup-Fenster
    }

    [RelayCommand]
    private void Select()
    {
        if (SelectedCamera != null)
        {
            _cameraService.SelectCamera(SelectedCamera);
            CloseAction?.Invoke(); // Schließt das Popup-Fenster
        }
    }
    [RelayCommand]
    private async Task GetAvailableCamerasAsync()
    {
        IsScanning = true;
        try
        {
            var devices = await _cameraService.GetAvailableCamerasAsync();

            Cameras.Clear();
            foreach (var device in devices)
            {
                Cameras.Add(device);
            }

            // Erste Kamera vorselektieren, falls vorhanden
            SelectedCamera = Cameras.Count > 0 ? Cameras[0] : null;
        }
        finally
        {
            IsScanning = false;
        }
    }
    public CameraSelectorViewModel(ICameraService cameraService)
    {
        _cameraService = cameraService;

        _ = GetAvailableCamerasAsync();
    }
}