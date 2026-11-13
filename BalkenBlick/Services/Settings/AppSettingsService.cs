using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using BalkenBlick.Persistence;

namespace BalkenBlick.Services.Settings
{
    public class AppSettingsService : IAppSettingsService
    {
        private readonly string _settingsFilePath;

        // Das ist die zentrale Instanz im Arbeitsspeicher (Single Source of Truth)
        public AppSettingsModel CurrentSettings { get; private set; } = new();

        // Event das bei Änderungen ausgelöst wird, damit andere Teile der App reagieren können
        public event EventHandler? SettingsChanged;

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

        public async Task SetBaseDirectoryAsync(string baseDirectory)
        {
            if (string.IsNullOrWhiteSpace(baseDirectory))
            {
                throw new ArgumentException("Base directory cannot be null or whitespace.", nameof(baseDirectory));
            }

            CurrentSettings.BaseDirectory = baseDirectory;
            await SaveSettingsAsync();
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }

        public async Task SetMotionSettingsAsync(double pixelThreshold, int historyFramesCount, double varianceThreshold)
        {
            if (pixelThreshold < 0 || historyFramesCount < 0 || varianceThreshold < 0)
            {
                throw new ArgumentException("Motion settings must be positive or null values.");
            }

            CurrentSettings.MotionPixelThreshold = pixelThreshold;
            CurrentSettings.MotionHistoryFramesCount = historyFramesCount;
            CurrentSettings.MotionVarThreshold = varianceThreshold;
            await SaveSettingsAsync();
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }

        public async Task SetPreAndPostRollFramesAsync(byte preRollFrames, byte postRollFrames)
        {
            CurrentSettings.PreRollFrames = preRollFrames;
            CurrentSettings.PostRollFrames = postRollFrames;
            await SaveSettingsAsync();
            SettingsChanged?.Invoke(this, EventArgs.Empty);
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