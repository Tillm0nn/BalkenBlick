using Avalonia.Input;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Settings
{
    public interface ILogService
    {
        Task LogAsync(string message);
    }
    public class LogService : ILogService
    {
        bool log = true; // TODO: Log-Level aus den Einstellungen laden, z.B. _appSettingsService.CurrentSettings.LogLevel

        public LogService()
        {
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
