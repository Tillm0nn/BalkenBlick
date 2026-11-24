using BalkenBlick.Models;
using BalkenBlick.Persistence;
using BalkenBlick.Services.Camera;
using BalkenBlick.Services.Settings;
using Microsoft.Data.Sqlite;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace BalkenBlick.Services
{
    public interface IEventService
    {
        EventEntity? CurrentEvent { get; } // Property des Typs EventSettingsModel die öffentlich zugänglich ist.
        bool HasEventContext { get; } // Property, öffentlich, gibt es aktuell ein geöffnetes Event? 

        event EventHandler? CurrentEventChanged; // Event das gefeuert wird, wenn sich etwas am Current Event ändert.
        event EventHandler? EventClosed; // Event das gefauert wird, wenn es kein Event mehr gibt.
        event EventHandler<int>? FrameNumberLoaded;

        Task CreateNewEventAsync(string? eventName);
        Task LoadEventAsync(string eventPath);
        Task CloseEventAsync();
    }
    public class EventService : IEventService
    {
        private readonly IAppSettingsService _appSettingsService;
        private readonly ILogService _logService;
        private readonly IFrameIndexingService _frameIndexingService;
        private readonly Lazy<IFramePersistenceService> _framePersistenceService;

        public EventEntity? CurrentEvent { get; private set; }
        public bool HasEventContext { get; private set; } = false;

        public event EventHandler? CurrentEventChanged;
        public event EventHandler? EventClosed;
        public event EventHandler<int>? FrameNumberLoaded;

        public EventService(IAppSettingsService appSettingsService,
            ILogService logService,
            IFrameIndexingService frameIndexingService,
            Lazy<IFramePersistenceService> framePersistenceService)
        {
            _appSettingsService = appSettingsService;
            _logService = logService;
            _frameIndexingService = frameIndexingService;
            _framePersistenceService = framePersistenceService;
        }

        public async Task CreateNewEventAsync(string? eventName)
        {
            var eventPath = Path.Combine(_appSettingsService.CurrentSettings.BaseDirectory, eventName ?? "");

            if (Directory.Exists(eventPath) || File.Exists(eventPath) || eventPath == _appSettingsService.CurrentSettings.BaseDirectory || eventName == "Neues Event")
            {
                eventName = "Neues Event" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                eventPath = Path.Combine(_appSettingsService.CurrentSettings.BaseDirectory, eventName);
                await _logService.LogAsync($"Event Name empty, creating default: {eventName}");
            }

            CurrentEvent = new EventEntity
            {
                EventName = eventName,
                EventPath = eventPath
            };

            Directory.CreateDirectory(eventPath);
            Directory.CreateDirectory(Path.Combine(eventPath, "Attempt-Export"));

            HasEventContext = true;

            //TODO Event in DB Speichern und laden

            await _logService.LogAsync($"New Event created: Name: {eventName}   Path: {eventPath}");
            CurrentEventChanged?.Invoke(this, EventArgs.Empty);
        }

        public async Task LoadEventAsync(string eventPath)
        {
            if (!Directory.Exists(eventPath))
            {
                await _logService.LogAsync($"Event directory not found: {eventPath}");
                throw new DirectoryNotFoundException($"Event directory not found: {eventPath}");
            }

            var eventName = Path.GetFileName(eventPath);

            CurrentEvent = new EventEntity
            {
                EventName = eventName,
                EventPath = eventPath
            };

            HasEventContext = true;

            await LoadAndSetFrameNumberAsync(eventPath);

            await _logService.LogAsync($"Event loaded: Name: {eventName}   Path: {eventPath}");
            CurrentEventChanged?.Invoke(this, EventArgs.Empty);
        }

        public async Task CloseEventAsync()
        {
            CurrentEvent = null;
            HasEventContext = false;
            EventClosed?.Invoke(this, EventArgs.Empty);
            CurrentEventChanged?.Invoke(this, EventArgs.Empty);
            await _logService.LogAsync("Event closed.");
        }

        private async Task LoadAndSetFrameNumberAsync(string eventPath, CancellationToken cancellationToken = default)
        {
            int frameNumber = await _framePersistenceService.Value.PrepareEventAsync(eventPath, cancellationToken).ConfigureAwait(false);
            _frameIndexingService.SetLastFrameNumber(frameNumber);

            FrameNumberLoaded?.Invoke(this, frameNumber);
        }
    }
}