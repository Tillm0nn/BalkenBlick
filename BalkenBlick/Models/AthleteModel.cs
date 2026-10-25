using OpenCvSharp.Face;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Text;

namespace BalkenBlick.Models
{
    public class AthleteModel
    {
        public int SequenceNumber { get; set; }
        public int? Bib { get; set; }
        public string Name { get; set; } = string.Empty;

        public ObservableCollection<AttemptModel> Attempts { get; set; } = new();

        public string DisplayName
        {
            get
            {
                string? bibText = string.IsNullOrWhiteSpace(Convert.ToString(Bib)) ? "-" : Convert.ToString(Bib);
                string nameText = string.IsNullOrWhiteSpace(Name) ? "" : $" {Name}";
                return $"#{SequenceNumber} [{bibText}]{nameText}";
            }
        }
    }
}
