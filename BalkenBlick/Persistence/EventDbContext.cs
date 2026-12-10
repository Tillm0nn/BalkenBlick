using System;
using System.Collections.Generic;
using System.Text;
using BalkenBlick.Services;
using BalkenBlick.Models;
using Microsoft.EntityFrameworkCore;
using System.IO;
using BalkenBlick.Services.Settings;
using System.Diagnostics;

namespace BalkenBlick.Persistence
{
    public class EventDbContext : DbContext
    {
        private readonly IEventService _eventService;
        private readonly ILogService _logService;

        public EventDbContext(
            DbContextOptions<EventDbContext> options,
            IEventService eventService,
            ILogService logService)
            : base(options)
        {
            _eventService = eventService;
            _logService = logService;

            Database.EnsureCreated(); // Erstellt die Datenbank, wenn sie noch nicht existiert
        }

        public DbSet<EventEntity> EventSettings => Set<EventEntity>();
        public DbSet<AthleteEntity> Athletes => Set<AthleteEntity>();
        public DbSet<AttemptEntity> Attempts => Set<AttemptEntity>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            // Holt sich dynamisch den Pfad aus dem aktuellen Event-Kontext
            Debug.WriteLine("OnConfiguration EventDbContext.cs called");
            var eventPath = _eventService.CurrentEvent?.EventPath;
            if (!string.IsNullOrEmpty(eventPath))
            {
                var dbPath = Path.Combine(eventPath, "event.db");
                optionsBuilder.UseSqlite($"Data Source={dbPath}");
            }
        }
    }
}
