using BalkenBlick.Models;
using BalkenBlick.Persistence;
using BalkenBlick.Services.Settings;
using DirectShowLib;
using Microsoft.Extensions.Primitives;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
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

        /// <summary>
        /// Asynchronously retrieves all available cameras using the platform-specific camera detection implementation.
        /// Supports Windows (DirectShow), macOS (AVFoundation) and Linux (Video4Linux2).
        /// </summary>
        /// <param name="cancellationToken">
        /// Token used to cancel the camera enumeration.
        /// </param>
        /// <returns>
        /// A task representing the asynchronous operation, containing a list of detected cameras.
        /// </returns>
        /// <exception cref="PlatformNotSupportedException">
        /// Thrown when camera detection is not supported on the current operating system.
        /// </exception>     
        public async Task<IReadOnlyList<CameraDeviceModel>> GetAvailableCamerasAsync(CancellationToken cancellationToken = default)
        {
            if (OperatingSystem.IsWindows())
            {
                return GetWindowsCameras(cancellationToken);
            }

            if (OperatingSystem.IsMacOS())
            {
                return GetMacCameras(cancellationToken);
            }

            if (OperatingSystem.IsLinux())
            {
                return GetLinuxCameras(cancellationToken);
            }

            throw new PlatformNotSupportedException(
                "Camera detection is not supported on this platform.");
        }

        /// <summary>
        /// Selects the specified camera as the active camera and raises the
        /// <see cref="CameraChanged"/> event to notify subscribers about the change.
        /// </summary>
        /// <param name="camera">The camera to select. If null, no action is performed.</param>
        public void SelectCamera(CameraDeviceModel camera)
        {
            if (camera == null) 
                return;

            ActiveCamera = camera;
            Debug.WriteLine($"Kamera gewählt: [{camera.Index}] {camera.Name} ({camera.Width}x{camera.Height}, {camera.Fps}, {camera.Codec})");
            CameraChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Updates the capture settings of the currently active camera and raises the
        /// <see cref="CameraChanged"/> event to notify subscribers about the changes.
        /// If no camera is active, no action is performed.
        /// </summary>
        /// <param name="width">The desired video frame width in pixels.</param>
        /// <param name="height">The desired video frame height in pixels.</param>
        /// <param name="fps">The desired frame rate in frames per second.</param>
        /// <param name="codec">The desired video codec.</param>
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

        /// <summary>
        /// Enumerates all available video input devices using DirectShow.
        /// </summary>
        /// <param name="cancellationToken">
        /// Token used to cancel the camera enumeration.
        /// </param>
        /// <returns>
        /// A list of detected cameras with their respective indices, names and device paths.
        /// </returns>
        private static IReadOnlyList<CameraDeviceModel> GetWindowsCameras(CancellationToken cancellationToken)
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

        /// <summary>
        /// Enumerates available cameras on macOS using the AVFoundation backend of OpenCV.
        /// Cameras are identified by their OpenCV device indices.
        /// </summary>
        /// <param name="cancellationToken">
        /// Token used to cancel the camera enumeration.
        /// </param>
        /// <returns>
        /// A list of detected cameras with their respective OpenCV indices.
        /// </returns>
        private static IReadOnlyList<CameraDeviceModel> GetMacCameras(CancellationToken cancellationToken)
        {
            var foundCameras = new List<CameraDeviceModel>();
            
            // Maximale Anzahl zu prüfender Kameraindizes
            const int maxCameraIndex = 10;

            for (int i = 0; i < maxCameraIndex; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    using var capture = new VideoCapture(
                        i,
                        VideoCaptureAPIs.AVFOUNDATION);

                    if (!capture.IsOpened())
                        continue;

                    foundCameras.Add(new CameraDeviceModel
                    {
                        Index = i,
                        Name = $"Camera {i}",
                        DevicePath = string.Empty
                    });
                }
                catch (OpenCvSharpException)
                {
                    // Kameraindex nicht verfügbar
                }
            }
            
            return foundCameras;
        }

        /// <summary>
        /// Enumerates available cameras on Linux using the Video4Linux2 (V4L2) backend of OpenCV.
        /// Camera devices are discovered through the /dev/video* device files.
        /// </summary>
        /// <param name="cancellationToken">
        /// Token used to cancel the camera enumeration.
        /// </param>
        /// <returns>
        /// A list of detected cameras with their respective OpenCV indices and device paths.
        /// </returns>
        private static IReadOnlyList<CameraDeviceModel> GetLinuxCameras(CancellationToken cancellationToken)
        {
            var foundCameras = new List<CameraDeviceModel>();

            var videoDevices = Directory.GetFiles("/dev", "video*")
                .Select(path => new
                {
                    Path = path,
                    Name = Path.GetFileName(path)
                })
                .Select(device =>
                {
                    var number = device.Name.Substring("video".Length);

                    return int.TryParse(number, out int index)
                        ? new { device.Path, Index = (int?)index }
                        : new { device.Path, Index = (int?)null };
                })
                .Where(device => device.Index.HasValue)
                .OrderBy(device => device.Index)
                .ToList();

            foreach (var device in videoDevices)
            {
                cancellationToken.ThrowIfCancellationRequested();

                int index = device.Index!.Value;

                try
                {
                    using var capture = new VideoCapture(
                        index,
                        VideoCaptureAPIs.V4L2);

                    if (!capture.IsOpened())
                        continue;

                    foundCameras.Add(new CameraDeviceModel
                    {
                        Index = index,
                        Name = $"Camera {index}",
                        DevicePath = device.Path
                    });
                }
                catch (OpenCvSharpException)
                {
                    // Gerät konnte nicht geöffnet werden
                }
            }

            return foundCameras;
        }
    }
}
