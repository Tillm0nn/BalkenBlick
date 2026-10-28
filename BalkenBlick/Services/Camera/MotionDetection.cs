using System;
using BalkenBlick.Models;
using BalkenBlick.Services.Camera.Interfaces;
using BalkenBlick.Services.Settings;
using OpenCvSharp;

namespace BalkenBlick.Services.Camera
{
    public class MotionDetection : IMotionDetection, IDisposable
    {
        private readonly IAppSettingsService _appSettingsService;
        private readonly BackgroundSubtractorMOG2? _mog2;
        private bool _disposed;

        /// <summary>
        /// Konstruktor für die Bewegungserkennung.
        /// </summary>
        public MotionDetection(IAppSettingsService appSettingsService)
        {
            _appSettingsService = appSettingsService;

            int history = appSettingsService.CurrentSettings.MotionHistoryFramesCount;
            double varThreshold = appSettingsService.CurrentSettings.MotionVarThreshold;

            _mog2 = BackgroundSubtractorMOG2.Create(history, varThreshold, detectShadows: false);
        }

        /// <summary>
        /// Verarbeitet ein einzelnes Frame und prüft, ob Bewegung stattfindet.
        /// </summary>
        /// <param name="frame">Das Original-Frame (BGR)</param>
        /// <param name="maskOutput">Gibt die binäre Bewegungsmaske zurück (Weiß = Bewegung, Schwarz = Kein Hintergrund)</param>
        /// <returns>True, wenn Bewegung erkannt wurde, sonst False.</returns>
        public bool Detect(Mat frame, out Mat maskOutput)
        {
            maskOutput = new Mat();
            if (_mog2 == null || frame.Empty()) return false;

            using var gray = new Mat();
            using var fgMask = new Mat();

            // 1. Konvertierung in Graustufen zur Reduzierung der Datenmenge (Performance)
            Cv2.CvtColor(frame, gray, ColorConversionCodes.BGR2GRAY);

            // 2. Weichzeichnen, um Sensor-Rauschen zu minimieren (verhindert Fehlalarme)
            Cv2.GaussianBlur(gray, gray, new Size(5, 5), 0);

            // 3. Hintergrundsubtraktion anwenden
            _mog2.Apply(gray, fgMask);

            // 4. Bereinigung durch Schwellenwert (Threshold)
            Cv2.Threshold(fgMask, maskOutput, 240, 255, ThresholdTypes.Binary);

            // 5. Zählen der veränderten Pixel
            int nonZeroCount = Cv2.CountNonZero(maskOutput);

            double motionPixelThreshold = _appSettingsService.CurrentSettings.MotionPixelThreshold;

            // Prüfung, ob der Schwellenwert überschritten wird
            return nonZeroCount > motionPixelThreshold;
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _mog2?.Dispose();
                _disposed = true;
            }
        }
    }
}