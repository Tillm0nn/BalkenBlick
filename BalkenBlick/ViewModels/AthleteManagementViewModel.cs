using System;
using System.Collections.Generic;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BalkenBlick.Models;
using System.Collections.ObjectModel;
using OpenCvSharp.XFeatures2D;
using System.Linq;

namespace BalkenBlick.ViewModels
{
    public partial class AthleteManagementViewModel : ObservableObject  
    {
        // Die Liste aller Athleten
        [ObservableProperty]
        private ObservableCollection<AthleteModel> _athletes = new(); //[cite: 8]

        // Der aktuell in der Tabelle ausgewählte Athlet
        [ObservableProperty]
        private AthleteModel? _selectedAthlete;

        [ObservableProperty]
        private AttemptModel? _selectedAttempt;

        [ObservableProperty]
        private int? _activeBibInputBox;

        [RelayCommand]
        private void AddAthlete(int? bibValue = null)
        {
            // Logik, um einen neuen Athleten hinzuzufügen
            var newAthlete = new AthleteModel
            {
                SequenceNumber = Athletes.Count + 1,
                Name = "Neuer Athlet",
                Bib = bibValue
            };
            Athletes.Add(newAthlete);
        }

        [RelayCommand]
        private void RemoveAthlete()
        {
            // Logik, um den ausgewählten Athleten zu entfernen
            if (SelectedAthlete != null)
            {
                Athletes.Remove(SelectedAthlete);
                SelectedAthlete = null; // Optional: Auswahl zurücksetzen
            }
        }

        public void AddAttempt()
        {
            var athlete = SelectedAthlete;

            if (ActiveBibInputBox != null){
                athlete = Athletes.FirstOrDefault(a => a.Bib == ActiveBibInputBox.Value);
                if(athlete == null)
                {
                    //Athlet mit nicht vorhandener Bib hinzufügen
                    AddAthlete(ActiveBibInputBox.Value);
                }
            }

            if (athlete != null)
            {
                athlete.Attempts.Add(new AttemptModel());
            }

            SelectedAthlete = athlete; // Set the selected athlete to the one we just added an attempt for
            ActiveBibInputBox = null; // Reset the active input box after adding an attempt
        }

        private void RemoveAttempt(AthleteModel athlete, AttemptModel attempt)
        {
            if (athlete != null && attempt != null)
            {
                athlete.Attempts.Remove(attempt);
            }
        }
        public AthleteManagementViewModel()
        {
            Athletes.Add(new AthleteModel { SequenceNumber = 1, Bib = 101, Name = "Max Mustermann" });
            Athletes.Add(new AthleteModel { SequenceNumber = 2, Bib = 102, Name = "Erika Musterfrau" });
        }
    }
}
