using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.IO;
using System.Linq;

namespace BalkenBlick.ViewModels
{
    public partial class NewEventInputViewModel : ObservableObject
    {
        [ObservableProperty]
        private string _eventNameInput = "Neues Event";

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

        public Action<string?>? EventCreatedAction { get; set; }
        public Action? CloseAction { get; set; }

        [RelayCommand]
        private void Ok()
        {
            if (string.IsNullOrWhiteSpace(EventNameInput))
                return;

            EventCreatedAction?.Invoke(EventNameInput);
        }

        [RelayCommand]
        private void Cancel()
        {
            EventCreatedAction?.Invoke(null);
            CloseAction?.Invoke();
        }
    }
}