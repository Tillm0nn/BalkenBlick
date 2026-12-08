using System;
using System.Collections.Generic;
using System.Text;

namespace BalkenBlick.Persistence
{
    public class AppSettingsModel
    {
        public string BaseDirectory { get; set; } = System.IO.Path.Combine(
            System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments),
            "BalkenBlick"
        );

        //=====================
        //Kamera
        //=====================
        public int Width { get; set; } = 640;
        public int Height { get; set; } = 480;
        public double Fps { get; set; } = 120;
        public string Codec { get; set; } = "MJPG";
        public int Exposure { get; set; } = -7;

        //Bewegungserkennungs Einstellungen
        public int MotionPixelThreshold { get; set; } = 1000 ; // Wie viele Pixel sich ändern müssen, damit es als Bewegung zählt Empfehlung 500 - 2.000
        public int MotionHistoryFramesCount { get; set; } = 120; // Wie viele Frames als History verwendet werden Empfehlung 30-50.          NICHT ZUR LAUFZEIT ANPASSBAR!!! 
        public double LearningRate { get; set; } = -1; // Wie Aggresiv das aktuelle Frame den Hintergrund verändert: -1 automatisch. 
        public double MotionVarThreshold { get; set; } = 25; //Ab wann ein einzelnes Pixel als geändert angesehen wird EMpfehlung 25-35

        //Frames vor / Nach erkannter Bewegung die gespeichert werden
        public byte PreRollFrames { get; set; } = 10;
        public byte PostRollFrames { get; set; } = 10;
    }
}