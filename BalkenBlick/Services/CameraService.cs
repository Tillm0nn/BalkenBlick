using BalkenBlick.Models;
using BalkenBlick.Persistence;
using BalkenBlick.Services.Settings;
using DirectShowLib;
using Microsoft.Extensions.Primitives;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BalkenBlick.Services
{
    public interface ICameraService
    {
        CameraDeviceModel? ActiveCamera { get; } // Property des Typs EventSettingsModel die öffentlich zugänglich ist.
        Task<IReadOnlyList<CameraDeviceModel>> GetAvailableCamerasAsync(CancellationToken cancellationToken = default);
        void SelectCamera(CameraDeviceModel camera);
        void ChangeCameraSettings(int width, int height, double fps, string codec);
        event EventHandler? CameraChanged;
    }
    public class CameraService : ICameraService
    {
        private readonly IAppSettingsService _appSettingsService;
        public CameraDeviceModel? ActiveCamera { get; private set; }
        public event EventHandler? CameraChanged;

        public CameraService(IAppSettingsService appSettingsService) 
        {
            _appSettingsService = appSettingsService;
        }

        public async Task<IReadOnlyList<CameraDeviceModel>> GetAvailableCamerasAsync(CancellationToken cancellationToken = default)
        {
            var foundCameras = new List<CameraDeviceModel>();

            DsDevice[] systemCameras = DsDevice.GetDevicesOfCat(FilterCategory.VideoInputDevice);

            for (int i = 0; i < systemCameras.Length; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var foundCamera = new CameraDeviceModel
                {
                    Index = i,
                    Name = systemCameras[i].Name,
                    DevicePath = systemCameras[i].DevicePath
                    //TODO Auflösung und FrameRate abfragen
                };

                foundCameras.Add(foundCamera);
            }
            return foundCameras;
        }

        public void SelectCamera(CameraDeviceModel camera)
        {
            if (camera == null) 
                return;

            ActiveCamera = camera;
            Debug.WriteLine($"Kamera gewählt: [{camera.Index}] {camera.Name} ({camera.Width}x{camera.Height}, {camera.Fps}, {camera.Codec})");
            CameraChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ChangeCameraSettings(int width, int height, double fps, string codec)
        {
            if (ActiveCamera == null)
                return;
            ActiveCamera.Width = width;
            ActiveCamera.Height = height;
            ActiveCamera.Fps = fps;
            ActiveCamera.Codec = codec;
            Debug.WriteLine($"Kamera geändert: ({width}x{height}, {fps}, {codec})");
            CameraChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
