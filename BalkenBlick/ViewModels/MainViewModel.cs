using Avalonia.Controls.ApplicationLifetimes;
using BalkenBlick.Views;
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
    [ObservableProperty]
    private string? _activeCamera = "Keine Kamera ausgewählt.";
    [RelayCommand]
    private void OpenCameraSelector()
    {
        var popupViewModel = new CameraSelectorViewModel();

        var popupWindow = new CameraSelectorWindow
        {
            DataContext = popupViewModel
        };

        popupViewModel.CameraSelectedAction = (chosenCamera) =>
        {
            if (chosenCamera != null)
            {
                ActiveCamera = chosenCamera; // In Haupt-ViewModel speichern!
            }
            popupWindow.Close();
        };

        popupViewModel.CloseAction = () => popupWindow.Close();

        popupWindow.Show();
    }

    [RelayCommand]
    private void OpenCameraSettings()
    {
        //bisher nix :)
    }


    [ObservableProperty]
    public partial string Greeting { get; set; } = "Welcome to Avalonia!";
}
