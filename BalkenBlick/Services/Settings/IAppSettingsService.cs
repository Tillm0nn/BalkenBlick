using System;
using System.Threading.Tasks;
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
            double pixelThreshold,
            int historyFramesCount,
            double varianceThreshold);
        Task SetPreAndPostRollFramesAsync(
            byte preRollFrames,
            byte postRollFrames);
    }
}