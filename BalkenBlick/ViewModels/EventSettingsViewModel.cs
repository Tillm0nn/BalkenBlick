using BalkenBlick.Models;
using BalkenBlick.Services;
using BalkenBlick.Services.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Threading.Tasks;
using System;
using BalkenBlick.Persistence;
namespace BalkenBlick.ViewModels
{
    public partial class EventSettingsViewModel : ObservableObject
    {
        private readonly IEventService _eventService;
        private readonly IDialogService _dialogService;
        private readonly IAppSettingsService _appSettingsService;
        private readonly ILogService _logService;

        private readonly Func<NewEventInputViewModel> _newEventInputVmFactory;

        public EventEntity? EventEntity => _eventService.CurrentEvent;  

        [ObservableProperty]
        private string _currentEventNameDisplay = "Kein Event ausgewählt";

        //public bool HasEventContext => _eventService.HasEventContext;

        [ObservableProperty]
        private bool _hasEventContext;

        public EventSettingsViewModel(
            IEventService eventService,
            IAppSettingsService appSettingsService,
            IDialogService dialogService,
            ILogService logService,
            Func<NewEventInputViewModel> newEventInputVmFactory)
        {
            _eventService = eventService;
            _appSettingsService = appSettingsService;
            _dialogService = dialogService;
            _logService = logService;
            _newEventInputVmFactory = newEventInputVmFactory;

            _eventService.CurrentEventChanged += OnCurrentEventChanged;
        }

        private void OnCurrentEventChanged(object? sender, EventArgs e)
        {
            _logService.LogAsync("Current Event changed. Updating EventSettingsViewModel properties.");
            if (_eventService.HasEventContext)
            {
                CurrentEventNameDisplay = _eventService.CurrentEvent?.EventName ?? throw new InvalidOperationException("Event name is null");
            }
            else
            {
                CurrentEventNameDisplay = "Kein Event ausgewählt";
            }

            _logService.LogAsync($"HasEventContext: {_eventService.HasEventContext}");
            HasEventContext = _eventService.HasEventContext;
            OnPropertyChanged(nameof(EventEntity));
        }

        [RelayCommand]
        private async Task ChooseDirectoryAsync()
        {
            string? selectedPath = await _dialogService.ShowFolderPickerAsync("Ordner auswählen");
            if (!string.IsNullOrEmpty(selectedPath))
            {
                await _appSettingsService.SetBaseDirectoryAsync(selectedPath);
                await _logService.LogAsync($"New Base directory set to: {selectedPath}");
            }
        }

        [RelayCommand]
        private async Task NewEventAsync()
        {
            var popupViewModel = _newEventInputVmFactory();

            await _dialogService.ShowDialogAsync(
                popupViewModel,
                bindClose: close => popupViewModel.CloseAction = close);
            
            
            /*var inputViewModel = new NewEventInputViewModel();
            var inputWindow = new BalkenBlick.Views.EventInputWindow
            {
                DataContext = inputViewModel
            };

            inputViewModel.EventCreatedAction = async (selectedEventName) =>
            {
                await _logService.LogAsync($"Creating new event! User chose Name: {selectedEventName}");
                await _eventService.CreateNewEventAsync(selectedEventName);
                inputWindow.Close();
            };

            inputViewModel.CloseAction = () => inputWindow.Close();
            inputWindow.Show();*/
        }

        [RelayCommand]
        private async Task OpenEventAsync()
        {
            string? selectedPath = await _dialogService.ShowFolderPickerAsync("Event Ordner auswählen");
            if (!string.IsNullOrEmpty(selectedPath))
            {
                try
                {
                    await _eventService.LoadEventAsync(selectedPath);
                }
                catch (InvalidOperationException ex)
                {
                    await _logService.LogAsync(ex.Message);
                }
            }
        }

        [RelayCommand]
        private async Task ExitEventAsync()
        {
            await _eventService.CloseEventAsync();
            // Logik zum Beenden des Events
        }
    }
}