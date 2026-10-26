using BalkenBlick.Models;
using BalkenBlick.Services; // Namespace deines Services
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Diagnostics;
using System.Threading.Tasks;

namespace BalkenBlick.ViewModels
{
    public partial class EventSettingsViewModel : ObservableObject
    {
        private readonly IEventService _eventService;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasEventKontext))] // <-- Hinzufügen
        private EventSettingsModel? _eventSettingsModel = new EventSettingsModel();

        [ObservableProperty]
        private string _currentEventNameDisplay = "Kein Event ausgewählt";

        public bool HasEventKontext => EventSettingsModel != null && !string.IsNullOrWhiteSpace(EventSettingsModel.EventName) && EventSettingsModel.EventName != "Neues Event";

        // Dependency Injection des EventServices
        public EventSettingsViewModel(IEventService eventService)
        {
            _eventService = eventService;
        }

        [RelayCommand]
        private async Task NewEventAsync()
        {
            // 1. ViewModel des Dialogs instanziieren
            var inputViewModel = new EventInputViewModel();

            // 2. Das Fenster erstellen und das DataContext setzen
            // (Achte darauf, ob dein Fenster EventInputWindow oder EventInputDialog heißt)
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

                    // UI-Anzeige aktualisieren
                    CurrentEventNameDisplay = selectedEventName;

                    OnPropertyChanged(nameof(HasEventSelected)); 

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
        private void ExitApplication()
        {
            // Logik zum Beenden der Anwendung
        }
    }
}