using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using BalkenBlick.Models;
using BalkenBlick.Services.Settings;
using Microsoft.Data.Sqlite;

namespace BalkenBlick.Services
{
    public class EventService : IEventService
    {
        private readonly IAppSettingsService _appSettingsService;

        private EventSettingsModel? _currentEvent; // Erstellt ein privates Feld vom Typ EventSettingsModel, das das aktuelle Event speichert.

        public EventSettingsModel? CurrentEvent => _currentEvent; // Erstellt eine öffentliche Property, die das aktuelle Event zurückgibt. Sie ist nur lesbar, da sie keinen Setter hat.

        public bool HasEventContext => CurrentEvent != null &&
                                       !string.IsNullOrWhiteSpace(CurrentEvent.EventName) &&
                                       CurrentEvent.EventName != "Neues Event";
        public event EventHandler? CurrentEventChanged;
        public event EventHandler? EventCreatedOrLoaded;
        public event EventHandler? EventCreated;
        public event EventHandler? EventLoaded;
        public event EventHandler? EventClosed;

        public EventService(IAppSettingsService appSettingsService)
        {
            _appSettingsService = appSettingsService;
        }

        public async Task CreateNewEventAsync(string eventName)
        {
            if (string.IsNullOrWhiteSpace(eventName)) return;

            var eventPath = string.IsNullOrWhiteSpace(_appSettingsService.CurrentSettings.BaseDirectory)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "BalkenBlick", eventName)
                : Path.Combine(_appSettingsService.CurrentSettings.BaseDirectory, eventName);

            // 1. Model zentral anlegen
            _currentEvent = new EventSettingsModel
            {
                EventName = eventName,
                EventPath = eventPath
            };

            // 2. Ordnerstruktur & DB aufbauen
            Directory.CreateDirectory(eventPath);
            Directory.CreateDirectory(Path.Combine(eventPath, "Attempt-Export"));

            var dbPath = Path.Combine(eventPath, "event.db");

            Debug.WriteLine($"New Event created: Name: {eventName}   Path: {eventPath}");
            CurrentEventChanged?.Invoke(this, EventArgs.Empty);
            EventCreated?.Invoke(this, EventArgs.Empty);
        }

        public async Task LoadEventAsync(string eventPath)
        {

        }

        public async Task CloseEventAsync()
        {

        }
    }
}