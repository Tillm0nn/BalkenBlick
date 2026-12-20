using BalkenBlick.Models;
using BalkenBlick.Persistence;
using BalkenBlick.Services.Camera;
using BalkenBlick.Services.Image;
using Microsoft.EntityFrameworkCore;
using OpenCvSharp.Bioinspired;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BalkenBlick.Services
{
    public class AthleteService : IAthleteService
    {
        private readonly IDbContextFactory<EventDbContext> _eventDbFactory;
        private readonly IEventService _eventService;
        private readonly IAttemptExport _attemptExport;
        private readonly IDisplayService _displayService;

        public event EventHandler<int>? JumpToAttempt;

        public AthleteService(
            IDbContextFactory<EventDbContext> eventDbFactory,
            IEventService eventService,
            IAttemptExport attemptExport,
            IDisplayService displayService)
        {
            _eventDbFactory = eventDbFactory;
            _eventService = eventService;
            _attemptExport = attemptExport;
            _displayService = displayService;
        }

        private async Task<EventDbContext> CreateContextAsync()
        {
            if (!_eventService.HasEventContext)
            {
                throw new InvalidOperationException("Es ist kein Event geöffnet.");
            }

            return await _eventDbFactory.CreateDbContextAsync();
        }

        public async Task<List<AthleteEntity>> GetAllAthletesAsync()
        {
            await using var context = await CreateContextAsync();
            return await context.Athletes
                .Include(a => a.Attempts)
                .ToListAsync();
        }

        public async Task<AthleteEntity> AddAthleteAsync(AthleteEntity athleteEntity)
        {
            await using var context = await CreateContextAsync();
            context.Athletes.Add(athleteEntity);
            await context.SaveChangesAsync();
            return athleteEntity;
        }

        public async Task<AthleteEntity> EditAthleteAsync(AthleteEntity athleteEntity)
        {
            await using var context = await CreateContextAsync();
            context.Athletes.Update(athleteEntity);
            await context.SaveChangesAsync();
            return athleteEntity;
        }

        public async Task DeleteAthleteAsync(int athleteId)
        {
            await using var context = await CreateContextAsync();
            var athleteEntityToDelete = new AthleteEntity { Id = athleteId };

            context.Athletes.Attach(athleteEntityToDelete);
            context.Athletes.Remove(athleteEntityToDelete);

            await context.SaveChangesAsync();
        }

        public async Task<AttemptEntity> AddAttemptAsync(int athleteId)
        {
            await using var context = await CreateContextAsync();
            var athlete = await context.Athletes
                .Include(a => a.Attempts)
                .SingleOrDefaultAsync(a => a.Id == athleteId)
                ?? throw new InvalidOperationException(
                    $"Athlete mit ID {athleteId} wurde nicht gefunden.");

            FrameModel currentlyDisplayedFrame = await _displayService.GetCurrentFrameModelAsync()
                ?? throw new InvalidOperationException("No Frame currently displayed.");

            var attemptEntity = new AttemptEntity
            {
                AthleteEntityId = athleteId,
                AttemptNumber = athlete.Attempts.Count + 1,
                Timestamp = currentlyDisplayedFrame.Timestamp
                    ?? throw new InvalidOperationException("Current frame has no timestamp."),
                FrameNumber = currentlyDisplayedFrame.Number
                    ?? throw new InvalidOperationException("Current frame has no frame number.")
            };

            await _attemptExport.ExportAttempt(attemptEntity, athlete);

            context.Attempts.Add(attemptEntity);
            await context.SaveChangesAsync();
            return attemptEntity;
        }

        public async Task DeleteAttemptAsync(int attemptId)
        {
            await using var context = await CreateContextAsync();
            var attemptEntityToDelete = new AttemptEntity { Id = attemptId };

            context.Attempts.Attach(attemptEntityToDelete);
            context.Attempts.Remove(attemptEntityToDelete);

            await context.SaveChangesAsync();
        }

        public async Task JumpToAttemptAsync(int attemptId)
        {
            await using var context = await CreateContextAsync();
            var attemptEntity = await context.Attempts
                .AsNoTracking()
                .SingleOrDefaultAsync(a => a.Id == attemptId)
                ?? throw new InvalidOperationException($"Attempt mit ID {attemptId} wurde nicht gefunden.");

            JumpToAttempt?.Invoke(this, attemptEntity.FrameNumber);
        }
    }
}
