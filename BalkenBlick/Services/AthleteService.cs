using BalkenBlick.Models;
using BalkenBlick.Persistence;
using BalkenBlick.Services.Camera;
using BalkenBlick.Services.Image;
using Microsoft.EntityFrameworkCore;
using OpenCvSharp.Bioinspired;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BalkenBlick.Services
{
    public class AthleteService : IAthleteService
    {
        private readonly IDbContextFactory<EventDbContext> _eventDbFactory;
        private readonly IAttemptExport _attemptExport;
        private readonly IDisplayService _displayService;

        public AthleteService(
            IDbContextFactory<EventDbContext> eventDbFactory,
            IAttemptExport attemptExport,
            IDisplayService displayService)
        {
            _eventDbFactory = eventDbFactory;
            _attemptExport = attemptExport;
            _displayService = displayService;
        }

        public async Task<List<AthleteEntity>> GetAllAthletesAsync()
        {
            using var context = _eventDbFactory.CreateDbContext();
            return await context.Athletes
                .Include(a => a.Attempts)
                .ToListAsync();
        }

        public async Task<AthleteEntity> AddAthleteAsync(AthleteEntity athleteEntity)
        {
            using var context = _eventDbFactory.CreateDbContext();
            context.Athletes.Add(athleteEntity);
            await context.SaveChangesAsync();
            return athleteEntity;
        }

        public async Task<AthleteEntity> EditAthleteAsync(AthleteEntity athleteEntity)
        {
            using var context = _eventDbFactory.CreateDbContext();
            context.Athletes.Update(athleteEntity);
            await context.SaveChangesAsync();
            return athleteEntity;
        }

        public async Task DeleteAthleteAsync(int athleteId)
        {
            using var context = _eventDbFactory.CreateDbContext();
            var athleteEntityToDelete = new AthleteEntity { Id = athleteId };

            context.Athletes.Attach(athleteEntityToDelete);
            context.Athletes.Remove(athleteEntityToDelete);

            await context.SaveChangesAsync();
        }

        public async Task<AttemptEntity> AddAttemptAsync(int athleteId)
        {
            using var context = _eventDbFactory.CreateDbContext();

            var athlete = await context.Athletes
                .SingleOrDefaultAsync(a => a.Id == athleteId)
                ?? throw new InvalidOperationException(
                    $"Athlete mit ID {athleteId} wurde nicht gefunden.");

            FrameModel currentlyDisplayedFrame = await _displayService.GetCurrentFrameModelAsync() ?? throw new Exception("No Frame currently Displayed!");

            var attemptEntity = new AttemptEntity
            {
                AthleteEntityId = athleteId,
                AttemptNumber = athlete.Attempts.Count + 1,
                Timestamp = currentlyDisplayedFrame.Timestamp ?? throw new Exception("Now Timestamp for current frame!"),
                FrameNumber = currentlyDisplayedFrame.Number ?? throw new Exception("No Frame Number for current frame!")
            };

            await _attemptExport.ExportAttempt(attemptEntity, athlete);

            context.Attempts.Add(attemptEntity);
            await context.SaveChangesAsync();
            return attemptEntity;
        }

        public async Task DeleteAttemptAsync(int attemptId)
        {
            using var context = _eventDbFactory.CreateDbContext();
            var attemptEntityToDelete = new AttemptEntity { Id = attemptId };

            context.Attempts.Attach(attemptEntityToDelete);
            context.Attempts.Remove(attemptEntityToDelete);

            await context.SaveChangesAsync();
        }

        public async Task JumpToAttemptAsync(int attemptId)
        {
            using var context = _eventDbFactory.CreateDbContext();
            var attemptEntity = await context.Attempts
                .AsNoTracking()
                .SingleOrDefaultAsync(a => a.Id == attemptId)
                ?? throw new InvalidOperationException($"Attempt mit ID {attemptId} wurde nicht gefunden.");
            
            await _displayService.SelectFrameForDisplayAsync(attemptEntity.FrameNumber, CancellationToken.None);
        }
    }
}
