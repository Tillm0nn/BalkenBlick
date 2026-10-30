using System.Threading.Tasks;
using BalkenBlick.Models;

namespace BalkenBlick.Services.Camera
{
    public interface IEventService
    {
        EventSettingsModel? CurrentEvent { get; set; } // Property des Typs EventSettingsModel die öffentlich zugänglich ist.
        bool HasEventContext { get; } // Property, öffentlich, gibt es aktuell ein geöffnetes Event? 

        event EventHandler? EventLoaded; // Event das gefeuert wird, wenn es ein Neues Event gibt
        event EventHandler? EventClosed; // Event das gefauert wird, wenn es kein Event mehr gibt.

        Task CreateNewEventAsync(string eventName, string baseDirectory);
        Task CloseEventAsync();
    }
}