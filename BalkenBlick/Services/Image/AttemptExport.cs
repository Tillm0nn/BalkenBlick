using BalkenBlick.Persistence;
using BalkenBlick.Services.Camera;
using BalkenBlick.Services.Settings;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Image
{
    public interface IAttemptExport
    {
        Task ExportAttempt(AttemptEntity attempt, AthleteEntity athlete);
    }
    public class AttemptExport : IAttemptExport
    {
        private readonly IEventService _eventService;
        private readonly IFramePersistenceService _framePersistanceService;


        public AttemptExport(
            IEventService eventService,
            IFramePersistenceService framePersistenceService)
        {
            _eventService = eventService;
            _framePersistanceService = framePersistenceService;
        }

        public async Task ExportAttempt(AttemptEntity attempt, AthleteEntity athlete)
        {
            string filename = $"[{(athlete.Bib.ToString() ?? "----")}]-{athlete.Name ?? "{Athlete not named}"}-AttemptNumber {attempt.AttemptNumber}-{attempt.Timestamp.ToString("HH_mm_ss")}.jpeg";
            if (_eventService.CurrentEvent is null) throw new Exception("Current Event is null");
            if (_eventService.CurrentEvent.EventPath is null) throw new Exception("Event Path is null");
            string exportDir = Path.Combine(_eventService.CurrentEvent.EventPath, "Attempt-Export");
            string exportPath = Path.Combine(exportDir, filename);

            byte[] jpegBytes = (await _framePersistanceService.ReadFrameJpegAsync(attempt.FrameNumber))?.JpegBytes
                ?? throw new Exception("Frame für AttemptExport nicht vorhanden!");

            await File.WriteAllBytesAsync(exportPath, jpegBytes);
        }
    }
}
