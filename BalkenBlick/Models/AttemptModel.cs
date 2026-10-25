using System;
using System.Collections.Generic;
using System.Text;

namespace BalkenBlick.Models
{
    public class AttemptModel
    {
        public string UniqueIdentifier { get; set; } = Guid.NewGuid().ToString();
        public int AttemptNumber { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public int MkvFrameNumber { get; set; }

    }
}
