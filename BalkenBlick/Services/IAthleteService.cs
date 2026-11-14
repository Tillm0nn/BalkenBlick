using BalkenBlick.Persistence;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace BalkenBlick.Services
{
    public interface IAthleteService
    {
        Task<List<AthleteEntity>> GetAllAthletesAsync();
        Task<AthleteEntity> AddAthleteAsync(AthleteEntity athleteEntity);
        Task<AthleteEntity> EditAthleteAsync(AthleteEntity athleteEntity);
        Task DeleteAthleteAsync(int athleteId);
        Task<AttemptEntity> AddAttemptAsync(AttemptEntity attemptEntity);
        Task DeleteAttemptAsync(int attemptId);
    }
}
