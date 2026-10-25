using BalkenBlick.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace BalkenBlick.ViewModels
{
    public partial class EventSettingsViewModel : ObservableObject
    {
        [ObservableProperty]
        private EventSettingsModel? _eventSettingsModel = new EventSettingsModel();

        [RelayCommand]
        private void NewEvent()
        {
            // Logik zum Erstellen eines neuen Events
            if (EventSettingsModel == null)
            {
                EventSettingsModel = new EventSettingsModel();
            }
            Directory.CreateDirectory(EventSettingsModel.EventPath);
            Debug.WriteLine($"Neues Event erstellt: {EventSettingsModel.EventPath}");
        }
        [RelayCommand]
        private void OpenEvent()
        {
            // Logik zum Öffnen einer Datei
        }
        [RelayCommand]
        private void SaveEvent()
        {
            // Logik zum Speichern einer Datei

        }
        [RelayCommand]
        private void ExitApplication()
        {
            // Logik zum Beenden der Anwendung
        }
    }
}
