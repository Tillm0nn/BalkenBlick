using Avalonia.Data;
using BalkenBlick.Models;
using BalkenBlick.Persistence;
using BalkenBlick.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenCvSharp.XFeatures2D;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BalkenBlick.ViewModels
{
    public partial class AthleteManagementViewModel : ObservableObject  
    {
        private readonly IAthleteService _athleteService;

        // Die Liste aller Athleten
        public ObservableCollection<AthleteModel> Athletes { get; set; } = new();
        
        // Der aktuell in der Tabelle ausgewählte Athlet
        [ObservableProperty]
        private AthleteModel? _selectedAthlete;

        [ObservableProperty]
        private AttemptModel? _selectedAttempt;

        [ObservableProperty]
        private int? _activeBibInputBox;

        public AthleteManagementViewModel(IAthleteService athleteService)
        {
            _athleteService = athleteService;
        }

        [RelayCommand]
        public async Task LoadDataAsync()
        {
            var entities = await _athleteService.GetAllAthletesAsync();
            Athletes.Clear();

            foreach (var entity in entities)
            {
                var athleteVm = new AthleteModel
                {
                    Id = entity.Id,
                    AthleteName = entity.Name,
                    Bib = entity.Bib,
                    SequenceNumber = entity.SequenceNumber
                };

                // Versuche mappen
                foreach (var attempt in entity.Attempts)
                {
                    athleteVm.Attempts.Add(new AttemptModel
                    {
                        Id = attempt.Id,
                        AttemptNumber = attempt.AttemptNumber,
                        AttemptTime = attempt.Timestamp
                    });
                }

                Athletes.Add(athleteVm);
            }
        }


        [RelayCommand]
        public async Task AddAthleteAsync(int? bib)
        {
            // Entity erstellen
            var newEntity = new AthleteEntity
            {
                Name = "Neuer Athlet",
                Bib = bib,
                SequenceNumber = Athletes.Count + 1
            };

            // In DB speichern (Service generiert ID)
            await _athleteService.AddAthleteAsync(newEntity);

            // UI sofort aktualisieren
            var newVm = new AthleteModel
            {
                Id = newEntity.Id,
                AthleteName = newEntity.Name,
                SequenceNumber = newEntity.SequenceNumber
            };

            Athletes.Add(newVm);
        }

        [RelayCommand]
        public async Task DeleteSelectedAthleteAsync()
        {
            if (SelectedAthlete == null) return;

            int idToDelete = SelectedAthlete.Id;

            // In DB löschen über den Service
            await _athleteService.DeleteAthleteAsync(idToDelete);

            // UI sofort aktualisieren (fliegt direkt aus dem DataGrid)
            Athletes.Remove(SelectedAthlete);
            SelectedAthlete = null;
        }

        public async Task AddAttemptAsync()
        {
            var athlete = SelectedAthlete;

            if (ActiveBibInputBox != null){
                athlete = Athletes.FirstOrDefault(a => a.Bib == ActiveBibInputBox.Value);
                if(athlete == null)
                {
                    //Athlet mit nicht vorhandener Bib hinzufügen
                    await AddAthleteAsync(ActiveBibInputBox.Value);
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
    }
}
