using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;

namespace BalkenBlick.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    //======================================================
    //======================================================
    // Menü Reiter
    //======================================================
    //======================================================

    //======================================================
    // Datei
    //======================================================
    [RelayCommand]
    private void NewFile()
    {
        // Logik zum Erstellen einer neuen Datei
    }
    [RelayCommand]
    private void OpenFile()
    {
        // Logik zum Öffnen einer Datei
    }
    [RelayCommand]
    private void SaveFile()
    {
        // Logik zum Speichern einer Datei

    }
    [RelayCommand]
    private void ExitApplication()
    {
        // Logik zum Beenden der Anwendung
    }
    //======================================================
    // Kamera
    //======================================================
    // Speicher für verfügbare Kameras, ObservableProperty informiert die UI über Änderungen
    [ObservableProperty]
    private ObservableCollection<string> availableCameras = new();

    // Speicher für die ausgewählte Kamera, ObservableProperty informiert die UI über Änderungen
    [ObservableProperty]
    private string? selectedCamera;

    // Methode zum Laden der verfügbaren Kameras, RelayCommand wird durch drücken eines Buttons in der UI aufgerufen
    [RelayCommand]
    private void OpenCameraSelector()
    {
        // 1. Kameras am PC erkennen
        LoadAvailableCameras();

        // 2. Hier öffnen wir gleich das Auswahlfenster
        // (Dazu erstellen wir im nächsten Schritt ein kleines Fenster)
    }

    [RelayCommand]
    private void OpenCameraSettings()
    {
        //bisher nix :)
    }




    private void LoadAvailableCameras()
    {
        AvailableCameras.Clear();

        // Simulierter Test (später scannst du hier mit OpenCvSharp IDs 0, 1, 2... durch)
        AvailableCameras.Add("SVPro USB3.0 High-Speed Camera (Index 0)");
        AvailableCameras.Add("Webcam Standard (Index 1)");
    }

    [ObservableProperty]
    public partial string Greeting { get; set; } = "Welcome to Avalonia!";
}
