using System;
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

        public EventSettingsModel? CurrentEvent { get; set; }

        public bool HasEventContext => CurrentEvent != null &&
                                       !string.IsNullOrWhiteSpace(CurrentEvent.EventName) &&
                                       CurrentEvent.EventName != "Neues Event";

        public EventService(IAppSettingsService appSettingsService)
        {
            _appSettingsService = appSettingsService;
        }

        public async Task CreateNewEventAsync(string eventName, string baseDirectory)
        {
            if (string.IsNullOrWhiteSpace(eventName)) return;

            var eventPath = string.IsNullOrWhiteSpace(baseDirectory)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "BalkenBlick", eventName)
                : Path.Combine(baseDirectory, eventName);

            // 1. Model zentral anlegen
            CurrentEvent = new EventSettingsModel
            {
                EventName = eventName,
                EventPath = eventPath
            };

            // 2. Ordnerstruktur & DB aufbauen
            Directory.CreateDirectory(eventPath);
            Directory.CreateDirectory(Path.Combine(eventPath, "Attempt-Export"));

            var dbPath = Path.Combine(eventPath, "event.db");
            await InitializeDatabaseAsync(dbPath);
        }

        private async Task InitializeDatabaseAsync(string dbPath)
        {
            var connectionString = $"Data Source={dbPath}";
            using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync();

            var command = connection.CreateCommand();
            command.CommandText =
            @"
                CREATE TABLE IF NOT EXISTS Attempts (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Timestamp TEXT NOT NULL,
                    Details TEXT
                );
            ";
            await command.ExecuteNonQueryAsync();
        }
    }
}