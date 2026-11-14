using System;
using System.Collections.Generic;
using System.Text;
using BalkenBlick.Services;
using BalkenBlick.Models;
using Microsoft.EntityFrameworkCore;
using System.IO;

namespace BalkenBlick.Persistence
{
    public class EventDbContext : DbContext
    {
        private readonly IEventService _eventService;

        public EventDbContext(
            DbContextOptions<EventDbContext> options,
            IEventService eventService)
            : base(options)
        {
            _eventService = eventService;
        }

        public DbSet<EventEntity> EventSettings => Set<EventEntity>();
        public DbSet<AthleteEntity> Athletes => Set<AthleteEntity>();
        public DbSet<AttemptEntity> Attempts => Set<AttemptEntity>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            // Holt sich dynamisch den Pfad aus dem aktuellen Event-Kontext
            var eventPath = _eventService.CurrentEvent?.EventPath;
            if (!string.IsNullOrEmpty(eventPath))
            {
                var dbPath = Path.Combine(eventPath, "event.db");
                optionsBuilder.UseSqlite($"Data Source={dbPath}");
            }
        }
    }
}
