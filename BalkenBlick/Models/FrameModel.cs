using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;

namespace BalkenBlick.Models
{
    public partial class FrameModel
    {
        public byte[]? Bytes { get; set; } = null;
        public Mat Mat { get; set; } = new();
        public int? Number { get; set; } = null;
        public int? CaptureNumber { get; set; } = null; // PreMotionDetection. Many CaptureNumbers may not exist 
        public DateTime? Timestamp { get; set; } = null;

        public int refCount = 0;

        /// <summary>
        /// Erhöt den Referenzzähler threadsicher um 1.
        /// </summary>
        public void AddRef()
        {
            Interlocked.Increment(ref refCount);
        }

        /// <summary>
        /// Verringet den Referenzzähler threadsicher um 1, wenn niemand mehr auf das Frame verweist, wird es dem Pool zurückgegeben.
        /// </summary>
        public void Release()
        {
            Interlocked.Decrement(ref refCount);
            if (refCount == 0)
            {
                Reset();
            }
        }

        public void Reset()
        {
            Mat.SetTo(0);
            Number = null;
            Timestamp = null;
            refCount = 0;
        }

        public void Dispose()
        {
            Mat.Dispose();
        }
    }
}
