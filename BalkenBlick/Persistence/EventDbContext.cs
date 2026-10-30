using System;
using System.Collections.Generic;
using System.Text;
using BalkenBlick.Services;
using BalkenBlick.Models;
using Microsoft.EntityFrameworkCore;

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

        public DbSet<EventSettingsModel> EventSettings => Set<EventSettingsModel>();
        public DbSet<AthleteModel> Athletes => Set<AthleteModel>();
    }
}
