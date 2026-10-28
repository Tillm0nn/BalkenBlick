using System;
using System.Collections.Generic;
using BalkenBlick.Services.Camera.Interfaces;
using OpenCvSharp;

namespace BalkenBlick.Services.Camera
{
    public class MotionFrameItem
    {
        public Mat Frame { get; set; } = new();
        public bool HasMotion { get; set; }
        public DateTime Timestamp { get; set; }
        public Int32 FrameNumber { get; set; }
    }

    public class FrameProvider : IFrameProvider, IDisposable
    {
        private readonly int _maxBufferSize;
        private readonly List<MotionFrameItem> _buffer;
        private readonly object _lock = new();
        private bool _disposed;

        public FrameProvider(int maxBufferSize = 100)
        {
            _maxBufferSize = maxBufferSize;
            _buffer = new List<MotionFrameItem>(_maxBufferSize);
        }

        /// <summary>
        /// Nimmt ein Frame und den Bewegungsstatus entgegen und legt es im Ring-Buffer ab.
        /// </summary>
        public void AddFrame(Mat frame, bool hasMotion, Int32 frameNumber)
        {
            if (frame == null || frame.Empty()) return;

            var item = new MotionFrameItem
            {
                Frame = frame.Clone(), // Wichtig: Klonen, um Speicherüberschreibungen zu verhindern
                HasMotion = hasMotion,
                Timestamp = DateTime.Now,
                FrameNumber = frameNumber
            };

            lock (_lock)
            {
                // Wenn Puffer voll, ältestes Element sauber freigeben (Memory Leak Prevention)
                if (_buffer.Count >= _maxBufferSize)
                {
                    _buffer[0].Frame?.Dispose();
                    _buffer.RemoveAt(0);
                }

                _buffer.Add(item);
            }
        }

        /// <summary>
        /// Gibt eine Momentaufnahme des aktuellen Puffers für das MVVM-ViewModel zurück.
        /// </summary>
        public List<MotionFrameItem> GetBufferedItems()
        {
            lock (_lock)
            {
                var copy = new List<MotionFrameItem>(_buffer.Count);
                foreach (var item in _buffer)
                {
                    copy.Add(new MotionFrameItem
                    {
                        Frame = item.Frame.Clone(), // Sichere Klone für die UI / Consumer
                        HasMotion = item.HasMotion,
                        Timestamp = item.Timestamp
                    });
                }
                return copy;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;

            lock (_lock)
            {
                foreach (var item in _buffer)
                {
                    item.Frame?.Dispose();
                }
                _buffer.Clear();
                _disposed = true;
            }
        }
    }
}