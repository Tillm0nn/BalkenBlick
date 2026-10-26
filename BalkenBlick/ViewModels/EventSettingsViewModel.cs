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
        private EventSettingsModel? _eventSettingsModel = new EventSettingsModel();

        // Dependency Injection des EventServices
        public EventSettingsViewModel(IEventService eventService)
        {
            _eventService = eventService;
        }

        [RelayCommand]
        private async Task NewEventAsync()
        {
            if (EventSettingsModel == null)
            {
                EventSettingsModel = new EventSettingsModel();
            }

            // Logik an den Service übergeben
            await _eventService.CreateEventStructureAsync(EventSettingsModel.EventPath);

            Debug.WriteLine($"Neues Event mit SQLite-DB und Unterordner erstellt: {EventSettingsModel.EventPath}");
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