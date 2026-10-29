using BalkenBlick.Services.Camera.Interfaces;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace BalkenBlick.Services.Camera
{
    public class MkvPlaybackService : IMkvPlaybackService
    {
        private VideoCapture? _videoCapture;
        private string? _lastOpenedFilePath;
        private bool _disposed;

        public Mat? GetFrame(long globalFrameNumber, string mkvFilePath, IReadOnlyDictionary<long, long> liveIndexMap, IReadOnlyList<MotionFrameItem> ramBuffer)
        {
            // 1. SCHRITT A: Live im RAM-Puffer (FrameProvider) suchen (Ultrafast für Echtzeit)
            var foundInRam = ramBuffer.FirstOrDefault(x => x.FrameNumber == globalFrameNumber);
            if (foundInRam != null && foundInRam.Frame != null && !foundInRam.Frame.Empty())
            {
                return foundInRam.Frame.Clone();
            }

            // 2. SCHRITT B: Live in der Index-Map nachschlagen
            if (liveIndexMap.TryGetValue(globalFrameNumber, out long mkvIndex))
            {
                if (string.IsNullOrEmpty(mkvFilePath) || !File.Exists(mkvFilePath))
                    return null;

                try
                {
                    // VideoCapture cachen, aber Fehler beim Zugriff abfangen (falls Datei durch Writer gesperrt ist)
                    if (_videoCapture == null || _lastOpenedFilePath != mkvFilePath || !_videoCapture.IsOpened())
                    {
                        _videoCapture?.Release();
                        _videoCapture?.Dispose();

                        _videoCapture = new VideoCapture(mkvFilePath);
                        _lastOpenedFilePath = mkvFilePath;
                    }

                    if (_videoCapture.IsOpened())
                    {
                        _videoCapture.Set(VideoCaptureProperties.PosFrames, mkvIndex);

                        var frame = new Mat();
                        if (_videoCapture.Read(frame) && !frame.Empty())
                        {
                            return frame;
                        }
                        frame.Dispose();
                    }
                }
                catch (Exception)
                {
                    // Falls die Datei wegen des Writers gerade blockiert ist, sauberen Cleanup machen
                    _videoCapture?.Release();
                    _videoCapture?.Dispose();
                    _videoCapture = null;
                }
            }

            return null;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _videoCapture?.Release();
            _videoCapture?.Dispose();
            _disposed = true;
        }
    }
}