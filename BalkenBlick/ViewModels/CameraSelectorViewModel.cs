

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;

namespace BalkenBlick.ViewModels;

public partial class CameraSelectorViewModel : ViewModelBase
{
    public Action? CloseAction { get; set; }
    public Action<string?>? CameraSelectedAction { get; set; }

    // Speicher für verfügbare Kameras, ObservableProperty informiert die UI über Änderungen
    [ObservableProperty]
    private ObservableCollection<string> availableCameras = [];

    // Speicher für die ausgewählte Kamera, ObservableProperty informiert die UI über Änderungen
    [ObservableProperty]
    private string? selectedCamera;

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
            // Hier könntest du die ausgewählte Kamera weiterverarbeiten, z.B. in der Hauptanwendung speichern
        }
        CameraSelectedAction?.Invoke(SelectedCamera);
    }
    private void LoadAvailableCameras()
    {
        AvailableCameras.Clear();

        // Simulierter Test (später scannst du hier mit OpenCvSharp IDs 0, 1, 2... durch)
        AvailableCameras.Add("SVPro USB3.0 High-Speed Camera (Index 0)");
        AvailableCameras.Add("Webcam Standard (Index 1)");
    }

    public CameraSelectorViewModel()
    {
        LoadAvailableCameras();
    }
}