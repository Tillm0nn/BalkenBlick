using System;
using System.Threading.Tasks;
using BalkenBlick.Models;
using BalkenBlick.Persistence;

namespace BalkenBlick.Services
{
    public interface IEventService
    {
        //EventEntity? CurrentEvent { get;} // Property des Typs EventSettingsModel die öffentlich zugänglich ist.
        bool HasEventContext { get; } // Property, öffentlich, gibt es aktuell ein geöffnetes Event? 

        event EventHandler? CurrentEventChanged; // Event das gefeuert wird, wenn sich etwas am Current Event ändert.
        event EventHandler? EventCreatedOrLoaded;
        event EventHandler? EventCreated; // Event das gefeuert wird, wenn ein neues event erstellt wird.
        event EventHandler? EventLoaded; // Event das gefeuert wird, wenn es ein bestehendes Event geladen wird. 
        event EventHandler? EventClosed; // Event das gefauert wird, wenn es kein Event mehr gibt.

        Task CreateNewEventAsync(string eventName);
        Task LoadEventAsync(string eventPath);
        Task CloseEventAsync();
    }
}