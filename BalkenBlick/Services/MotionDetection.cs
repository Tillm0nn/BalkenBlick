using System;
using OpenCvSharp;

namespace BalkenBlick.Services
{
    public class MotionDetection : IDisposable
    {
        private readonly BackgroundSubtractorMOG2? _mog2;
        private readonly double _motionPixelThreshold;
        private bool _disposed;

        /// <summary>
        /// Konstruktor für die Bewegungserkennung.
        /// </summary>
        /// <param name="history">Anzahl der Frames, die für den Hintergrundmodell-Verlauf genutzt werden.</param>
        /// <param name="varThreshold">Sensitivitätsschwellenwert für das MOG2-Modell.</param>
        /// <param name="motionPixelThreshold">Anzahl veränderter Pixel, ab der von einer echten Bewegung gesprochen wird.</param>
        public MotionDetection(int history = 500, double varThreshold = 16, double motionPixelThreshold = 500.0)
        {
            _mog2 = BackgroundSubtractorMOG2.Create(history, varThreshold, detectShadows: false);
            _motionPixelThreshold = motionPixelThreshold;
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

            // Prüfung, ob der Schwellenwert überschritten wird
            return nonZeroCount > _motionPixelThreshold;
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