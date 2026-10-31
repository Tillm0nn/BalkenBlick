using CommunityToolkit.Mvvm.ComponentModel;
using OpenCvSharp.Face;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Text;

namespace BalkenBlick.Models
{
    public partial class AthleteModel : ObservableObject
    {
        public int Id { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(DisplayName))] 
        private string? _athleteName;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(DisplayName))] 
        private int? _bib;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(DisplayName))] 
        private int _sequenceNumber;

        // Für das DataGrid/UI: Die ObservableCollection der Versuche
        public ObservableCollection<AttemptModel> Attempts { get; set; } = new();

        public string? DisplayName
        {
            get
            {
                string? bibText = string.IsNullOrWhiteSpace(Convert.ToString(Bib)) ? "-" : Convert.ToString(Bib);
                string nameText = string.IsNullOrWhiteSpace(AthleteName) ? "" : $" {AthleteName}";
                return $"#{SequenceNumber} [{bibText}]{nameText}";
            }
        }
    }
}
