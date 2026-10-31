using BalkenBlick.Persistence;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace BalkenBlick.Services
{
    public class AthleteService : IAthleteService
    {
        private readonly IDbContextFactory<EventDbContext> _eventDbFactory;
        
        public AthleteService(
            IDbContextFactory<EventDbContext> eventDbFactory)
        {
            _eventDbFactory = eventDbFactory;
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

        public async Task DeleteAthleteAsync(int athleteId)
        {
            using var context = _eventDbFactory.CreateDbContext();
            var athleteEntityToDelete = new AthleteEntity { Id = athleteId };

            context.Athletes.Attach(athleteEntityToDelete);
            context.Athletes.Remove(athleteEntityToDelete);

            await context.SaveChangesAsync();
        }
    }
}
