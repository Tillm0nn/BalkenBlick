using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using BalkenBlick.Models;
using BalkenBlick.Services;
using BalkenBlick.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;

namespace BalkenBlick.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    //======================================================
    // Athletenverwaltung ViewModel zum Binden an die UI über AthleteVm
    //======================================================
    [ObservableProperty]
    private AthleteManagementViewModel _athleteVm = new();
    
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
    private int? _activeCameraIndex;
    [ObservableProperty]
    private CameraDeviceInfo? _activeCameraDetails;
    [ObservableProperty]
    private string? _activeCameraDisplay = "Keine Kamera ausgewählt.";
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

        var settingsViewModel = new CameraSettingsViewModel(ActiveCameraDetails);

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
    //Kamera Display Logik
    //======================================================
    public CameraDisplayService CameraDisplayService { get; }
    public MainViewModel(CameraDisplayService? cameraDisplayService = null)
    {
        CameraDisplayService = cameraDisplayService ?? new CameraDisplayService();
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
