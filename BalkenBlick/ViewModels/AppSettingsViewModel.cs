using BalkenBlick.Models;
using BalkenBlick.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace BalkenBlick.ViewModels
{
    public partial class AppSettingsViewModel : ObservableObject
    {
        private readonly IAppSettingsService _appSettingsService;

        // Das UI bindet direkt an diese Instanz des Services
        public AppSettingsModel Settings => _appSettingsService.CurrentSettings;

        public AppSettingsViewModel(IAppSettingsService appSettingsService)
        {
            _appSettingsService = appSettingsService;
        }

        [RelayCommand]
        private async Task SaveAsync()
        {
            // Speichert die Änderungen permanent auf die Festplatte
            await _appSettingsService.SaveSettingsAsync();
        }
    }
}