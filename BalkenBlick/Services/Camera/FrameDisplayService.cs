using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using OpenCvSharp;
using System.IO;
using BalkenBlick.Services.Camera.Interfaces;

namespace BalkenBlick.Services
{
    public partial class FrameDisplayService : ObservableObject, IFrameDisplayService
    {
        private readonly ICameraPipelineService _pipelineService;
        private readonly IMkvPlaybackService _playbackService;
        private readonly IEventService _eventService;


        /*
        [ObservableProperty]
        private Bitmap? _currentUiFrame;

        public void UpdateUiFrame(Bitmap? newFrame)
        {
            CurrentUiFrame?.Dispose(); // Altes Frame freigeben
            CurrentUiFrame = newFrame;
        }

        public void UpdateFrame(Mat? frame)
        {
            if (frame == null || frame.Empty())
            {
                UpdateUiFrame((Bitmap?)null);
                return;
            }

            // Konvertierung von Mat zu Avalonia-Bitmap direkt hier gekapselt
            using var memStream = new MemoryStream(frame.ToBytes());
            var bitmap = new Bitmap(memStream);

            UpdateUiFrame(bitmap);
        }*/

        public Mat? GetFrameForIndex(int value)
        {
            int mkvIndex = value;
            var sortedFrames = _pipelineService.GetSortedGlobalFrameNumbers();

            if (mkvIndex < 0 || mkvIndex >= sortedFrames.Count) return null;

            long targetGlobalFrame = sortedFrames[mkvIndex];
            string mkvPath = Path.Combine(_eventService.CurrentEvent?.EventPath ?? string.Empty, "frames.mkv");

            using var frame = _playbackService.GetFrame(
                targetGlobalFrame,
                mkvPath,
                _pipelineService.FrameIndexMap,
                _pipelineService.FrameProvider.GetBufferedItems()
            );

            return frame;
        }
    }
}