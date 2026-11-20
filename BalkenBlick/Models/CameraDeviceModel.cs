using System;
using System.Collections.Generic;
using System.Text;

namespace BalkenBlick.Models
{
    public class CameraDeviceModel
    {
        public int Index { get; set; }
        public string Name { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public double Fps { get; set; }
        public string Codec { get; set; } = "MJPG";
    }
}
