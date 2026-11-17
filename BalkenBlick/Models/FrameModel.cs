using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;

namespace BalkenBlick.Models
{
    public partial class FrameModel
    {
        public Mat Frame { get; set; } = new();
        public int? FrameNumber { get; set; } = null; 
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
            Frame.SetTo(0);
            FrameNumber = null;
            Timestamp = null;
            refCount = 0;
        }

        public void Dispose()
        {
            Frame.Dispose();
        }
    }
}
