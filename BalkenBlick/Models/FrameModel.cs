using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Text;

namespace BalkenBlick.Models
{
    public partial class FrameModel
    {
        public Mat Frame { get; set; } = new();
        public Int32 FrameNumber { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.Now;
    }
}
