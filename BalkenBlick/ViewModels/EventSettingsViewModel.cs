using BalkenBlick.Models;
using BalkenBlick.Services;
using BalkenBlick.Services.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Threading.Tasks;

namespace BalkenBlick.ViewModels
{
    public partial class EventSettingsViewModel : ObservableObject
    {
        private readonly IEventSettingsService _eventSettingsService;
        private readonly IDialogService _dialogService;
        private readonly IAppSettingsService _appSettingsService;

        public EventSettingsModel? EventSettingsModel => _eventSettingsService.CurrentEvent;

        [ObservableProperty]
        private string _currentEventNameDisplay = "Kein Event ausgewählt";

        public bool HasEventContext => _eventSettingsService.HasEventContext;

        public EventSettingsViewModel(IEventSettingsService eventSettingsService, IAppSettingsService appSettingsService, IDialogService dialogService)
        {
            _eventSettingsService = eventSettingsService;
            _dialogService = dialogService;
            _appSettingsService = appSettingsService;
        }

        [RelayCommand]
        private async Task ChooseDirectoryAsync()
        {
            string? selectedPath = await _dialogService.ShowFolderPickerAsync("Ordner auswählen");
            if (!string.IsNullOrEmpty(selectedPath))
            {
                _appSettingsService.CurrentSettings.BaseDirectory = selectedPath;
                await _appSettingsService.SaveSettingsAsync();
            }
        }

        [RelayCommand]
        private async Task NewEventAsync()
        {
            var inputViewModel = new EventInputViewModel();
            var inputWindow = new BalkenBlick.Views.EventInputWindow
            {
                DataContext = inputViewModel
            };

            inputViewModel.EventCreatedAction = async (selectedEventName) =>
            {
                if (!string.IsNullOrWhiteSpace(selectedEventName))
                {
                    var basePath = _appSettingsService.CurrentSettings.BaseDirectory;

                    // Zentral über den Service erzeugen lassen
                    await _eventSettingsService.CreateNewEventAsync(selectedEventName, basePath);

                    CurrentEventNameDisplay = selectedEventName;
                    OnPropertyChanged(nameof(EventSettingsModel));
                    OnPropertyChanged(nameof(HasEventContext));
                }
                inputWindow.Close();
            };

            inputViewModel.CloseAction = () => inputWindow.Close();
            inputWindow.Show();
        }
        [RelayCommand]
        private void OpenEvent()
        {
            // Logik zum Öffnen
        }

        [RelayCommand]
        private void SaveEvent()
        {
            // Logik zum Speichern
        }

        [RelayCommand]
        private void SaveAndExitEvent()
        {
            // Logik zum Beenden des Events
        }
    }
}