using System;
using System.Collections.Generic;
using System.Text;

namespace BalkenBlick.Persistence
{
    public class AttemptEntity
    {
        public int Id { get; set; } // Primärschlüssel
        public int AthleteEntityId { get; set; } // Fremdschlüssel (Convention)

        public int AttemptNumber { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public int MkvFrameNumber { get; set; }
    }
}
