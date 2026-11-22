using BalkenBlick.Persistence;
using BalkenBlick.Services.Image;
using Microsoft.EntityFrameworkCore;
using OpenCvSharp.Bioinspired;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace BalkenBlick.Services
{
    public class AthleteService : IAthleteService
    {
        private readonly IDbContextFactory<EventDbContext> _eventDbFactory;
        private readonly IAttemptExport _attemptExport;
        
        public AthleteService(
            IDbContextFactory<EventDbContext> eventDbFactory,
            IAttemptExport attemptExport)
        {
            _eventDbFactory = eventDbFactory;
            _attemptExport = attemptExport;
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

        public async Task<AttemptEntity> AddAttemptAsync(AttemptEntity attemptEntity)
        {
            using var context = _eventDbFactory.CreateDbContext();
            
            var athlete = await context.Athletes
                .SingleOrDefaultAsync(a => a.Id == attemptEntity.AthleteEntityId)
                ?? throw new InvalidOperationException(
                    $"Athlete mit ID {attemptEntity.AthleteEntityId} wurde nicht gefunden.");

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
    }
}
