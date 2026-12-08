using System;
using System.Threading.Tasks;
using Avalonia.Rendering.Composition;
using BalkenBlick.Persistence;

namespace BalkenBlick.Services.Settings
{
    public interface IAppSettingsService
    {
        AppSettingsModel CurrentSettings { get; }

        event EventHandler? SettingsChanged;

        Task LoadSettingsAsync();
        Task SetBaseDirectoryAsync(string baseDirectory);
        Task SetMotionSettingsAsync(
            int pixelThreshold,
            int historyFramesCount,
            double varianceThreshold,
            double learningRate);
        Task SetPreAndPostRollFramesAsync(
            byte preRollFrames,
            byte postRollFrames);

        Task SetCameraSettingsAsync(int width, int height, double fps, string codec, int exposure);
    }
}