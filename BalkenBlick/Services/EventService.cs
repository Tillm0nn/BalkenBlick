using System.IO;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

namespace BalkenBlick.Services
{
    public class EventService : IEventService
    {
        public async Task CreateEventStructureAsync(string eventPath)
        {
            if (string.IsNullOrWhiteSpace(eventPath))
                return;

            // 1. Haupt-Event-Ordner erstellen (falls nicht vorhanden)
            Directory.CreateDirectory(eventPath);

            // 2. Sub-Ordner "Attempt-Export" anlegen
            var attemptExportPath = Path.Combine(eventPath, "Attempt-Export");
            Directory.CreateDirectory(attemptExportPath);

            // 3. SQLite-Datenbank im Event-Pfad erstellen und initialisieren
            var dbPath = Path.Combine(eventPath, "event.db");
            await InitializeDatabaseAsync(dbPath);
        }

        private async Task InitializeDatabaseAsync(string dbPath)
        {
            var connectionString = $"Data Source={dbPath}";

            using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync();

            // Beispiel für eine initiale Tabelle (kann je nach Bedarf angepasst werden)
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