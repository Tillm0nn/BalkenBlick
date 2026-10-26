using System.Threading.Tasks;

namespace BalkenBlick.Services
{
    public interface IEventService
    {
        Task CreateEventStructureAsync(string eventPath);
    }
}