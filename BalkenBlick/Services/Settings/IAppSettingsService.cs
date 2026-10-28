using System.Threading.Tasks;
using BalkenBlick.Models;

namespace BalkenBlick.Services.Settings
{
    public interface IAppSettingsService
    {
        AppSettingsModel CurrentSettings { get; }
        Task LoadSettingsAsync();
        Task SaveSettingsAsync();
    }
}