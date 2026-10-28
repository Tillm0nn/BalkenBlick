using BalkenBlick.Models;
using BalkenBlick.Services; // Namespace deines Services
using BalkenBlick.Services.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace BalkenBlick.ViewModels
{
    public partial class EventSettingsViewModel : ObservableObject
    {
        private readonly IEventService _eventService;
        private readonly IDialogService _dialogService;
        private readonly IAppSettingsService _appSettingsService;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasEventKontext))]
        private EventSettingsModel? _eventSettingsModel = new EventSettingsModel();

        [ObservableProperty]
        private string _currentEventNameDisplay = "Kein Event ausgewählt";

        public bool HasEventKontext => EventSettingsModel != null && !string.IsNullOrWhiteSpace(EventSettingsModel.EventName) && EventSettingsModel.EventName != "Neues Event";

        // Dependency Injection des EventServices
        public EventSettingsViewModel(IEventService eventService, IAppSettingsService appSettingsService, IDialogService dialogService)
        {
            _eventService = eventService;
            _dialogService = dialogService;
            _appSettingsService = appSettingsService;
        }


        /// <summary>
        /// Wählt ein Verzeichnis aus, indem die Events abgelegt werden.
        /// </summary>
        [RelayCommand]
        private async Task ChooseDirectoryAsync()
        {
            string? selectedPath = await _dialogService.ShowFolderPickerAsync("Ordner auswählen");

            if (!string.IsNullOrEmpty(selectedPath))
            {
                _appSettingsService.CurrentSettings.BaseDirectory = selectedPath;
                await _appSettingsService.SaveSettingsAsync(); // Speichern der Einstellungen
            }
        }

        /// <summary>
        /// Zeigt ein Dialogfenster zur Erstellung eines neuen Events an und aktualisiert die Event-Einstellungen
        /// asynchron basierend auf der Benutzereingabe.    
        /// </summary>
        [RelayCommand]
        private async Task NewEventAsync()
        {
            // 1. ViewModel des Dialogs instanziieren
            var inputViewModel = new EventInputViewModel();

            // 2. Das Fenster erstellen und das DataContext setzen
            var inputWindow = new BalkenBlick.Views.EventInputWindow
            {
                DataContext = inputViewModel
            };

            // 3. Callback definieren, wenn der User auf OK klickt
            inputViewModel.EventCreatedAction = async (selectedEventName) =>
            {
                if (!string.IsNullOrWhiteSpace(selectedEventName))
                {
                    // Model aktualisieren
                    if (EventSettingsModel == null)
                    {
                        EventSettingsModel = new EventSettingsModel();
                    }
                    
                    EventSettingsModel.EventName = selectedEventName;
                    
                    var basePath = _appSettingsService.CurrentSettings.BaseDirectory;

                    if (basePath == null)
                    {
                        EventSettingsModel.EventPath = Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                            "BalkenBlick",
                            selectedEventName);
                    }
                    else
                    {
                        EventSettingsModel.EventPath = Path.Combine(basePath, selectedEventName);
                    }

                    // UI-Anzeige aktualisieren
                    CurrentEventNameDisplay = selectedEventName;

                    OnPropertyChanged(nameof(HasEventKontext)); 

                    // Logik an den Service übergeben[cite: 1, 3]
                    await _eventService.CreateEventStructureAsync(EventSettingsModel.EventPath);

                    Debug.WriteLine($"Neues Event mit SQLite-DB und Unterordner erstellt: {EventSettingsModel.EventPath}");
                }
                // Fenster schließen
                inputWindow.Close();
            };

            // 4. Schließen-Aktion zuweisen
            inputViewModel.CloseAction = () => inputWindow.Close();

            // 5. Fenster anzeigen (nicht-blockierend oder wie bei deinen Kameras mit .Show())
            inputWindow.Show();
        }

        [RelayCommand]
        private void OpenEvent()
        {
            // Logik zum Öffnen eines Events
        }

        [RelayCommand]
        private void SaveEvent()
        {
            // Logik zum Speichern der Einstellungen
        }

        [RelayCommand]
        private void SaveAndExitEvent()
        {
            if (EventSettingsModel != null) {
                SaveEvent();
                // Logik zum löschen des EventKontexts 
            }
        }
    }
}