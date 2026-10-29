using BalkenBlick.Camera.Interfaces;
using BalkenBlick.Models;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Camera
{
    public class FrameCapture : IFrameCapture, IDisposable
    {
        private readonly CameraDeviceInfo _cameraDetails;
        private VideoCapture? _capture;
        private CancellationTokenSource? _cts;
        private Task? _captureTask;

        private readonly Mat?[] _buffer = new Mat?[100];
        private int _head = 0;
        private int _tail = 0;
        private int _count = 0;
        private readonly object _lock = new();

        public bool IsRunning => _captureTask != null && !_captureTask.IsCompleted;

        public FrameCapture(CameraDeviceInfo cameraDetails)
        {
            _cameraDetails = cameraDetails ?? throw new ArgumentNullException(nameof(cameraDetails));
        }

        public void Start()
        {
            if (IsRunning) return;

            _cts = new CancellationTokenSource();
            _captureTask = Task.Run(() => CaptureLoop(_cts.Token), _cts.Token);
        }

        public async Task StopAsync()
        {
            if (!IsRunning) return;

            _cts?.Cancel();
            try
            {
                if (_captureTask != null)
                {
                    await _captureTask;
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                _cts?.Dispose();
                _cts = null;
                _captureTask = null;
            }
        }

        private void CaptureLoop(CancellationToken cancellationToken)
        {
            var api = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? VideoCaptureAPIs.DSHOW : VideoCaptureAPIs.ANY;
            _capture = new VideoCapture(_cameraDetails.Index, api);

            if (!_capture.IsOpened())
            {
                throw new InvalidOperationException($"Kamera mit Index {_cameraDetails.Index} konnte nicht geöffnet werden.");
            }

            if (_cameraDetails.Width > 0) _capture.Set(VideoCaptureProperties.FrameWidth, _cameraDetails.Width);
            if (_cameraDetails.Height > 0) _capture.Set(VideoCaptureProperties.FrameHeight, _cameraDetails.Height);
            if (_cameraDetails.Fps > 0) _capture.Set(VideoCaptureProperties.Fps, _cameraDetails.Fps);

            using var frame = new Mat();

            while (!cancellationToken.IsCancellationRequested)
            {
                if (!_capture.Read(frame) || frame.Empty())
                {
                    Thread.Sleep(5);
                    continue;
                }

                var clonedFrame = frame.Clone();

                lock (_lock)
                {
                    if (_count == _buffer.Length)
                    {
                        _buffer[_tail]?.Dispose();
                        _tail = (_tail + 1) % _buffer.Length;
                        _count--;
                    }

                    _buffer[_head] = clonedFrame;
                    _head = (_head + 1) % _buffer.Length;
                    _count++;
                }
            }

            _capture.Release();
            _capture.Dispose();
            _capture = null;
        }

        public List<Mat> GetBufferedFrames()
        {
            lock (_lock)
            {
                var result = new List<Mat>(_count);
                int index = _tail;
                for (int i = 0; i < _count; i++)
                {
                    if (_buffer[index] != null && !_buffer[index]!.Empty())
                    {
                        result.Add(_buffer[index]!.Clone());
                    }
                    index = (index + 1) % _buffer.Length;
                }
                return result;
            }
        }


        public bool TryGetLatestFrame(out Mat frame)
        {
            frame = new Mat();
            lock (_lock)
            {
                if (_count == 0) return false;

                // Das neueste Frame liegt direkt vor _head im Ringpuffer
                int latestIndex = (_head - 1 + _buffer.Length) % _buffer.Length;
                var latest = _buffer[latestIndex];

                if (latest != null && !latest.Empty())
                {
                    frame = latest.Clone();
                    return true;
                }
                return false;
            }
        }


        public void Dispose()
        {
            StopAsync().GetAwaiter().GetResult();

            lock (_lock)
            {
                for (int i = 0; i < _buffer.Length; i++)
                {
                    _buffer[i]?.Dispose();
                    _buffer[i] = null;
                }
                _count = 0;
                _head = 0;
                _tail = 0;
            }
        }
    }
}