using Avalonia.Platform.Storage;
using BalkenBlick.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace BalkenBlick.ViewModels
{
    public partial class NewEventInputViewModel : ObservableObject
    {
        private readonly IEventService _eventService;
        
        public Action? CloseAction { get; set; }
        
        [ObservableProperty]
        private string _eventNameInput = "Neues Event";

        public NewEventInputViewModel(
            IEventService eventService
        )
        {
            _eventService = eventService;
        }

        // Sobald sich EventNameInput ändert, ungültige Zeichen entfernen
        partial void OnEventNameInputChanged(string value)
        {
            if (string.IsNullOrEmpty(value)) return;

            // Alle Zeichen entfernen, die laut Windows in Dateinamen ungültig sind
            var invalidChars = Path.GetInvalidFileNameChars();
            var sanitized = new string(value.Where(ch => !invalidChars.Contains(ch)).ToArray());

            if (sanitized != value)
            {
                // Wert korrigieren, falls ungültige Zeichen eingegeben wurden
                EventNameInput = sanitized;
            }
        }


        [RelayCommand]
        private async Task Ok()
        {
            await _eventService.CreateNewEventAsync(EventNameInput);
            CloseAction?.Invoke();
        }

        [RelayCommand]
        private void Cancel()
        {
            CloseAction?.Invoke();
        }
    }
}