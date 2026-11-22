using System;
using System.Collections.Generic;
using System.Text;

namespace BalkenBlick.Models
{
    public class CameraDeviceModel
    {
        public int Index { get; set; }
        public string Name { get; set; } = "Device name unavailable";
        public string DevicePath { get; set; } = "Device path unavailable";
        public int Width { get; set; } = 640;
        public int Height { get; set; } = 480;
        public double Fps { get; set; } = 120;
        public string Codec { get; set; } = "MJPG";
    }
}
