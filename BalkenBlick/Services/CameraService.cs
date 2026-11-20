using BalkenBlick.Models;
using BalkenBlick.Persistence;
using BalkenBlick.Services.Settings;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Text;

namespace BalkenBlick.Services
{
    public interface ICameraService
    {
        CameraDeviceModel? CurrentCamera { get; } // Property des Typs EventSettingsModel die öffentlich zugänglich ist.
        event EventHandler? CameraChanged;
    }
    public class CameraService
    {
        private readonly IAppSettingsService _appSettingsService;
        public CameraDeviceModel? CurrentCamera { get; private set; }
        public event EventHandler? CameraChanged;

        public CameraService(IAppSettingsService appSettingsService) 
        {
            _appSettingsService = appSettingsService;
        }

    }
}
