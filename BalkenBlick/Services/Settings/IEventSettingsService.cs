using System.Threading.Tasks;
using BalkenBlick.Models;

namespace BalkenBlick.Services.Settings
{
    public interface IEventSettingsService
    {
        EventSettingsModel? CurrentEvent { get; set; }
        bool HasEventContext { get; }
        Task CreateNewEventAsync(string eventName, string baseDirectory);
    }
}