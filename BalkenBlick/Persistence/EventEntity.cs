using System;
using System.Collections.Generic;
using System.Text;

namespace BalkenBlick.Persistence
{
    public class EventEntity
    {
        public int Id { get; set; } = 1; // Für die DB, da es nur ein Event geben kann, wird die Id immer auf 1 gesetzt.
        //TODO Event Service soll EventDaten in DB speichern.

        public string? EventName { get; set; }
        public string? EventPath { get; set; }
    }
}
