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
        public byte PreRollFrames { get; set; } = 0;
        public byte PostRollFrames { get; set; } = 0;
    }
}