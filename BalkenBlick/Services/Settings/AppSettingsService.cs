using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using BalkenBlick.Models;

namespace BalkenBlick.Services.Settings
{
    public class AppSettingsService : IAppSettingsService
    {
        private readonly string _settingsFilePath;

        // Das ist die zentrale Instanz im Arbeitsspeicher (Single Source of Truth)
        public AppSettingsModel CurrentSettings { get; private set; } = new();

        public AppSettingsService()
        {
            var appDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "BalkenBlick"
            );
            Directory.CreateDirectory(appDataFolder);
            _settingsFilePath = Path.Combine(appDataFolder, "settings.json");
        }

        public async Task LoadSettingsAsync()
        {
            try
            {
                if (File.Exists(_settingsFilePath))
                {
                    var jsonString = await File.ReadAllTextAsync(_settingsFilePath);
                    CurrentSettings = JsonSerializer.Deserialize<AppSettingsModel>(jsonString) ?? new();
                }
                else
                {
                    // Wenn keine da ist, Standardwerte speichern
                    await SaveSettingsAsync();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Fehler beim Laden: {ex.Message}");
                CurrentSettings = new();
            }
        }

        public async Task SaveSettingsAsync()
        {
            try
            {
                var options = new JsonSerializerOptions { WriteIndented = true };
                var jsonString = JsonSerializer.Serialize(CurrentSettings, options);
                await File.WriteAllTextAsync(_settingsFilePath, jsonString);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Fehler beim Speichern: {ex.Message}");
            }
        }
    }
}