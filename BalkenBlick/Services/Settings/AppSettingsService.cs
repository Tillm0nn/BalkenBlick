using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using BalkenBlick.Persistence;

namespace BalkenBlick.Services.Settings
{
    public class AppSettingsService : IAppSettingsService
    {
        private readonly ILogService _logService;

        private readonly string _settingsFilePath;

        // Das ist die zentrale Instanz im Arbeitsspeicher (Single Source of Truth)
        public AppSettingsModel CurrentSettings { get; private set; } = new();

        // Event das bei Änderungen ausgelöst wird, damit andere Teile der App reagieren können
        public event EventHandler? SettingsChanged;

        public AppSettingsService(ILogService logService)
        {
            _logService = logService;

            var appDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "BalkenBlick"
            );
            
            Directory.CreateDirectory(appDataFolder);
            _settingsFilePath = Path.Combine(appDataFolder, "settings.json");

            _logService.LogAsync($"AppSettingsService initialized. Settings file path: {_settingsFilePath}").GetAwaiter().GetResult();
        }

        public async Task LoadSettingsAsync()
        {
            await _logService.LogAsync($"Loading settings from {_settingsFilePath}");

            try
            {
                if (File.Exists(_settingsFilePath))
                {
                    await _logService.LogAsync("Settings file Found!");
                    var jsonString = File.ReadAllText(_settingsFilePath);
                    await _logService.LogAsync($"Settings file content: {jsonString}");
                    CurrentSettings = JsonSerializer.Deserialize<AppSettingsModel>(jsonString) ?? new();
                }
                else
                {
                    // Wenn keine da ist, Standardwerte speichern
                    await _logService.LogAsync($"Settings file not found. Creating default settings.");
                    await SaveSettingsAsync();
                }
            }
            catch (Exception ex)
            {
                await _logService.LogAsync($"Error loading settings: {ex.Message}. Using Fallback settings.");
                CurrentSettings = new();
            }

            await _logService.LogAsync($"Settings loaded: {JsonSerializer.Serialize(CurrentSettings)}");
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

        public async Task SetMotionSettingsAsync(int pixelThreshold, int historyFramesCount, double varianceThreshold, double learningRate)
        {
            if (pixelThreshold < 0 || historyFramesCount < 0 || varianceThreshold < 0 || !(learningRate != 0 | learningRate > -1))
            {
                throw new ArgumentException("Motion settings must be positive or null values.");
            }

            CurrentSettings.MotionPixelThreshold = pixelThreshold;
            CurrentSettings.MotionHistoryFramesCount = historyFramesCount;
            CurrentSettings.MotionVarThreshold = varianceThreshold;
            CurrentSettings.LearningRate = learningRate;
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

        /// <summary>
        /// Sets the camera settings.
        /// </summary>
        /// <param name="width">The width of the camera frame.</param>
        /// <param name="height">The height of the camera frame.</param>
        /// <param name="fps">The frames per second of the camera.</param>
        /// <param name="codec">The codec of the camera.</param>
        /// <param name="exposure">The exposure value of the camera.</param>
        public async Task SetCameraSettingsAsync(int width,int height, double fps, string codec, int exposure)
        {
            CurrentSettings.Width = width;
            CurrentSettings.Height = height;
            CurrentSettings.Fps = fps;
            CurrentSettings.Codec = codec;
            CurrentSettings.Exposure = exposure;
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