using System;
using System.Collections.Generic;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BalkenBlick.Models;
using System.Collections.ObjectModel;
using OpenCvSharp.XFeatures2D;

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
        private void AddAthlete()
        {
            // Logik, um einen neuen Athleten hinzuzufügen
            var newAthlete = new AthleteModel
            {
                SequenceNumber = Athletes.Count + 1,
                Name = "Neuer Athlet"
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

        public void AddAttempt(AthleteModel athlete)
        {
            if (athlete != null)
            {
                athlete.Attempts.Add(new AttemptModel());
            }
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
            Athletes.Add(new AthleteModel { SequenceNumber = 1, Bib = "101", Name = "Max Mustermann" });
            Athletes.Add(new AthleteModel { SequenceNumber = 2, Bib = "102", Name = "Erika Musterfrau" });
        }
    }
}
