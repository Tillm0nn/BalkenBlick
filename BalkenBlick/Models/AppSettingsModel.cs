using System;
using System.Collections.Generic;
using System.Text;

namespace BalkenBlick.Models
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

        //Bewegungserkennungs Einstellungen
        public double MotionPixelThreshold { get; set; } = 500; // Wie viele Pixel sich ändern müssen, damit es als Bewegung zählt
        public int MotionHistoryFramesCount { get; set; } = 500; // Wie viele Frames als History verwendet werden
        public double MotionVarThreshold { get; set; } = 16; //Ab wann ein einzelnes Pixel als geändert angesehen wird

        //Frames vor / Nach erkannter Bewegung die gespeichert werden
        public byte PreRollFrames { get; set; } = 0;
        public byte PostRollFrames { get; set; } = 0;
    }
}