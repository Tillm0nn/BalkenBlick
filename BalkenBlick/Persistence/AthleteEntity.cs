using BalkenBlick.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace BalkenBlick.Persistence
{
    public class AthleteEntity
    {
        public int Id { get; set; } //Primärschlüssel (Auto-Increment durch DB)

        public string Name { get; set; } = string.Empty;
        public int? Bib { get; set; }
        public int SequenceNumber { get; set; }

        // Die Liste für EF Core (normale ICollection)
        public ICollection<AttemptEntity> Attempts { get; set; } = new List<AttemptEntity>();
    }
}
