using Avalonia.Input;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Settings
{
    public class LogService : ILogService
    {
        private readonly IAppSettingsService _appSettingsService;
        bool log = true; // TODO: Log-Level aus den Einstellungen laden, z.B. _appSettingsService.CurrentSettings.LogLevel

        public LogService(IAppSettingsService appSettingsService)
        {
            _appSettingsService = appSettingsService;
            if (log == true)
            {
                Debug.WriteLine($"[{DateTime.Now}] LogService initialized.");
            }
        }

        public async Task LogAsync(string message)
        {
            if (log)
            {
                Debug.WriteLine($"[{DateTime.Now}] {message}");
            }
        }
    }
}
