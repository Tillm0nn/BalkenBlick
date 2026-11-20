using BalkenBlick.Models;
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
    public Action? CloseAction { get; set; }
    public Action<CameraDeviceModel?>? CameraSelectedAction { get; set; }

    // Speicher für verfügbare Kameras, ObservableProperty informiert die UI über Änderungen
    [ObservableProperty]
    private ObservableCollection<CameraDeviceModel> availableCameras = [];

    // Speicher für die ausgewählte Kamera, ObservableProperty informiert die UI über Änderungen
    [ObservableProperty]
    private CameraDeviceModel? selectedCamera;

    [ObservableProperty]
    private bool isScanning;

    [RelayCommand]
    private void Cancel()
    {
        // Logik zum Abbrechen der Auswahl
        CloseAction?.Invoke(); // Schließt das Popup-Fenster
    }

    [RelayCommand]
    private void Select()
    {
        // Logik zum Bestätigen der Auswahl
        if (SelectedCamera != null)
        {
            CameraSelectedAction?.Invoke(SelectedCamera);
        }
    }
    [RelayCommand]
    private async Task LoadAvailableCamerasAsync()
    {
        IsScanning = true;
        AvailableCameras.Clear();

        // ConcurrentBag ist thread-sicher und ideal, um Ergebnisse aus parallelen Threads zu sammeln
        var foundCameras = new ConcurrentBag<CameraDeviceModel>();

        await Task.Run(() =>
        {
            // Scant die Indizes 0 bis 3 komplett parallel
            Parallel.For(0, 4, i =>
            {
                try
                {
                    // Jedes VideoCapture-Objekt läuft in seinem eigenen Task-Thread
                    using var capture = new VideoCapture(i);

                    if (capture.IsOpened())
                    {
                        int width = (int)capture.Get(VideoCaptureProperties.FrameWidth);
                        int height = (int)capture.Get(VideoCaptureProperties.FrameHeight);
                        double fps = capture.Get(VideoCaptureProperties.Fps);

                        var cameraInfo = new CameraDeviceModel
                        {
                            Index = i,
                            Name = $"Device Index {i}",
                            Width = width > 0 ? width : 640,
                            Height = height > 0 ? height : 480,
                            Fps = fps > 0 ? fps : 30.0
                        };

                        foundCameras.Add(cameraInfo);
                    }
                }
                catch (Exception)
                {
                    // Ungültige Indizes werden ignoriert
                }
            });
        });

        // Zurück auf den UI-Thread wechseln, um die Collection zu befüllen
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            // Nach Index sortieren, da die parallelen Threads sie in beliebiger Reihenfolge finden können
            foreach (var cam in foundCameras.OrderBy(c => c.Index))
            {
                AvailableCameras.Add(cam);
            }

            if (AvailableCameras.Count > 0 && SelectedCamera == null)
            {
                SelectedCamera = AvailableCameras[0];
            }

            IsScanning = false;
        });
    }
    public CameraSelectorViewModel()
    {
        _ = LoadAvailableCamerasAsync();
    }
}