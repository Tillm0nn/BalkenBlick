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
        private readonly IAttemptExport _attemptExport;
        private readonly IDisplayService _displayService;
        public event EventHandler<int>? JumpToAttempt;

        private EventDbContext? _context;

        public AthleteService(
            IDbContextFactory<EventDbContext> eventDbFactory,
            IAttemptExport attemptExport,
            IDisplayService displayService)
        {
            _eventDbFactory = eventDbFactory;
            _attemptExport = attemptExport;
            _displayService = displayService;
        }

        public async Task CreateDbContext()
        {
            Debug.WriteLine("Creating DbContext in AthleteService");
            _context = _eventDbFactory.CreateDbContext();
        }

        public async Task<List<AthleteEntity>> GetAllAthletesAsync()
        {
            if(_context is null) throw new Exception("DbContext not initialized. Call CreateDbContext() first.");
            return await _context.Athletes
                .Include(a => a.Attempts)
                .ToListAsync();
        }

        public async Task<AthleteEntity> AddAthleteAsync(AthleteEntity athleteEntity)
        {
            if (_context is null) throw new Exception("DbContext not initialized. Call CreateDbContext() first.");
            _context.Athletes.Add(athleteEntity);
            await _context.SaveChangesAsync();
            return athleteEntity;
        }

        public async Task<AthleteEntity> EditAthleteAsync(AthleteEntity athleteEntity)
        {
            if (_context is null) throw new Exception("DbContext not initialized. Call CreateDbContext() first.");
            _context.Athletes.Update(athleteEntity);
            await _context.SaveChangesAsync();
            return athleteEntity;
        }

        public async Task DeleteAthleteAsync(int athleteId)
        {
            if (_context is null) throw new Exception("DbContext not initialized. Call CreateDbContext() first.");
            var athleteEntityToDelete = new AthleteEntity { Id = athleteId };

            _context.Athletes.Attach(athleteEntityToDelete);
            _context.Athletes.Remove(athleteEntityToDelete);

            await _context.SaveChangesAsync();
        }

        public async Task<AttemptEntity> AddAttemptAsync(int athleteId)
        {
            if (_context is null) throw new Exception("DbContext not initialized. Call CreateDbContext() first.");

            var athlete = await _context.Athletes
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

            _context.Attempts.Add(attemptEntity);
            await _context.SaveChangesAsync();
            return attemptEntity;
        }

        public async Task DeleteAttemptAsync(int attemptId)
        {
            if (_context is null) throw new Exception("DbContext not initialized. Call CreateDbContext() first.");
            var attemptEntityToDelete = new AttemptEntity { Id = attemptId };

            _context.Attempts.Attach(attemptEntityToDelete);
            _context.Attempts.Remove(attemptEntityToDelete);

            await _context.SaveChangesAsync();
        }

        public async Task JumpToAttemptAsync(int attemptId)
        {
            if (_context is null) throw new Exception("DbContext not initialized. Call CreateDbContext() first.");
            var attemptEntity = await _context.Attempts
                .AsNoTracking()
                .SingleOrDefaultAsync(a => a.Id == attemptId)
                ?? throw new InvalidOperationException($"Attempt mit ID {attemptId} wurde nicht gefunden.");

            JumpToAttempt?.Invoke(this, attemptEntity.FrameNumber);
        }
    }
}
