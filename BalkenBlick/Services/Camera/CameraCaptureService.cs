using BalkenBlick.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Camera
{
    public class FrameCapture : IDisposable
    {
        private readonly CameraDeviceInfo _cameraDetails;
        private VideoCapture? _capture;
        private CancellationTokenSource? _cts;
        private Task? _captureTask;

        // Fester Ring-Buffer für die letzten 100 Frames im RAM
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

        /// <summary>
        /// Startet die Hintergrund-Erfassung der Kamera.
        /// </summary>
        public void Start()
        {
            if (IsRunning)
            {
                return;
            }

            _cts = new CancellationTokenSource();

            _captureTask = Task.Run(() => CaptureLoop(_cts.Token), _cts.Token);
        }

        /// <summary>
        /// Stoppt die Erfassung und gibt Ressourcen frei.
        /// </summary>
        public async Task StopAsync()
        {
            if (!IsRunning)
            {
                return;
            }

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
                // Erwünscht beim Beenden des Tasks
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

            // Initialisierung von OpenCvSharp VideoCapture basierend auf dem Kamera-Index[cite: 1]
            _capture = new VideoCapture(_cameraDetails.Index, api);

            if (!_capture.IsOpened())
            {
                throw new InvalidOperationException($"Kamera mit Index {_cameraDetails.Index} konnte nicht geöffnet werden.");
            }

            // Konfiguration der Kamera-Parametern aus ActiveCameraDetails[cite: 1]
            if (_cameraDetails.Width > 0) _capture.Set(VideoCaptureProperties.FrameWidth, _cameraDetails.Width);
            if (_cameraDetails.Height > 0) _capture.Set(VideoCaptureProperties.FrameHeight, _cameraDetails.Height);
            if (_cameraDetails.Fps > 0) _capture.Set(VideoCaptureProperties.Fps, _cameraDetails.Fps);

            using var frame = new Mat();

            long frameCounter = 0;
            while (!cancellationToken.IsCancellationRequested)
            {
                if (!_capture.Read(frame) || frame.Empty())
                {
                    Thread.Sleep(5); // Kurze Pause, um CPU-Auslastung bei Lesefehlern zu minimieren
                    continue;
                }

                frameCounter++;
                if (frameCounter % 30 == 0) // Nicht bei jedem Frame loggen, um das Debug-Output-Fenster nicht zu fluten
                {
                }

                // Klonen des Frames, da 'frame' in der nächsten Schleife überschrieben wird
                var clonedFrame = frame.Clone();

                lock (_lock)
                {
                    // Wenn der Puffer voll ist, das älteste Frame aus dem RAM löschen (Dispose)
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

        /// <summary>
        /// Liefert eine Momentaufnahme aller aktuell im Puffer befindlichen Frames für das MVVM-ViewModel.
        /// </summary>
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
                        // Geklonte Instanzen zurückgeben, damit der Aufrufer sicher damit arbeiten kann
                        result.Add(_buffer[index]!.Clone());
                    }
                    index = (index + 1) % _buffer.Length;
                }
                return result;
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