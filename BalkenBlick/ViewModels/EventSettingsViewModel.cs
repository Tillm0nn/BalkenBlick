using BalkenBlick.Models;
using BalkenBlick.Services;
using BalkenBlick.Services.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Threading.Tasks;
using System;
namespace BalkenBlick.ViewModels
{
    public partial class EventSettingsViewModel : ObservableObject
    {
        private readonly IEventService _eventService;
        private readonly IDialogService _dialogService;
        private readonly IAppSettingsService _appSettingsService;

        public EventSettingsModel? EventSettingsModel => _eventService.CurrentEvent;  

        [ObservableProperty]
        private string _currentEventNameDisplay = "Kein Event ausgewählt";

        public bool HasEventContext => _eventService.HasEventContext;

        public EventSettingsViewModel(
            IEventService eventService,
            IAppSettingsService appSettingsService,
            IDialogService dialogService)
        {
            _eventService = eventService;
            _appSettingsService = appSettingsService;
            _dialogService = dialogService;

            _eventService.CurrentEventChanged += OnCurrentEventChanged;
        }

        private void OnCurrentEventChanged(object? sender, EventArgs e)
        {
            CurrentEventNameDisplay =
                _eventService.CurrentEvent?.EventName
                ?? "Kein Event ausgewählt";

            OnPropertyChanged(nameof(EventSettingsModel));
            OnPropertyChanged(nameof(HasEventContext));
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
            var inputViewModel = new NewEventInputViewModel();
            var inputWindow = new BalkenBlick.Views.EventInputWindow
            {
                DataContext = inputViewModel
            };

            inputViewModel.EventCreatedAction = async (selectedEventName) =>
            {
                if (!string.IsNullOrWhiteSpace(selectedEventName))
                {
                    // Zentral über den Service erzeugen lassen
                    // await _eventService.CreateNewEventAsync(selectedEventName);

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