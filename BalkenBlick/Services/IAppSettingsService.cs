using System.Threading.Tasks;
using BalkenBlick.Models;

namespace BalkenBlick.Services
{
    public interface IAppSettingsService
    {
        AppSettingsModel CurrentSettings { get; }
        Task LoadSettingsAsync();
        Task SaveSettingsAsync();
    }
}