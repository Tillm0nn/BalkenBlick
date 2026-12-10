using Avalonia.Data;
using BalkenBlick.Models;
using BalkenBlick.Persistence;
using BalkenBlick.Services;
using BalkenBlick.Services.Camera;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenCvSharp.XFeatures2D;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


//TODO: Adjust Sequence Number, when Athlete is deleted. Currenty not adjustet, wich leads, when adding a new Athlete to duploicated sequence number.

namespace BalkenBlick.ViewModels
{
    public partial class AthleteViewModel : ObservableObject  
    {
        private readonly IEventService _eventService;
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

        public AthleteViewModel(
            IAthleteService athleteService,
            IEventService eventService)
        {
            _athleteService = athleteService;
            _eventService = eventService;

            _eventService.CurrentEventChanged += OnCurrentEventChanged;
        }

        private void OnCurrentEventChanged(object? sender, EventArgs e)
        {
            if (_eventService.HasEventContext)
            {
                _athleteService.CreateDbContext().GetAwaiter().GetResult();
                LoadDataAsync().GetAwaiter().GetResult();
            }
            else
            {
                Athletes.Clear();
            }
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
                Bib = newEntity.Bib,
                SequenceNumber = newEntity.SequenceNumber
            };

            Athletes.Add(newVm);
        }

        public async Task EditSelectedAthleteAsync()
        {
            if (SelectedAthlete == null) return;

            // Entity erstellen
            var entityToUpdate = new AthleteEntity
            {
                Id = SelectedAthlete.Id,
                Name = SelectedAthlete.AthleteName ?? string.Empty,
                Bib = SelectedAthlete.Bib,
                SequenceNumber = SelectedAthlete.SequenceNumber
            };
            // In DB aktualisieren
            await _athleteService.EditAthleteAsync(entityToUpdate);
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
                    athlete = Athletes.FirstOrDefault(a => a.Bib == ActiveBibInputBox.Value);
                }
            }

            if (athlete is null) throw new Exception("Kein Athlet ausgewählt!");

            AttemptEntity attempt = await _athleteService.AddAttemptAsync(athlete.Id);

            athlete.Attempts.Add(new AttemptModel
            {
                Id = attempt.Id,
                AttemptNumber = attempt.AttemptNumber,
                AttemptTime = attempt.Timestamp
            });
            
            SelectedAthlete = athlete; // Set the selected athlete to the one we just added an attempt for
            ActiveBibInputBox = null; // Reset the active input box after adding an attempt
        }

        [RelayCommand]
        public async Task DeleteSelectedAttemptAsync()
        {

            Debug.WriteLine($"DeleteSelectedAttemptAsync called. SelectedAthlete: {SelectedAthlete?.AthleteName}, SelectedAttempt: {SelectedAttempt?.AttemptNumber}");
            var athlete = SelectedAthlete;
            var attempt = SelectedAttempt;

            if (athlete != null && attempt != null)
            {
                // Remove the attempt from the athlete's list
                athlete.Attempts.Remove(attempt);
                
                // Delete the attempt from the database
                await _athleteService.DeleteAttemptAsync(attempt.Id);
                
                // Reset the selected attempt
                SelectedAttempt = null;
            }
        }

        [RelayCommand]
        public async Task JumpToAttempt()
        {
            var attempt = SelectedAttempt;

            if (attempt != null)
            {
                await _athleteService.JumpToAttemptAsync(attempt.Id);
            }
        }
    }
}
