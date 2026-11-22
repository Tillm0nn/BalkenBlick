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
        private readonly IAppSettingsService _appSettingsService;
        private readonly IFramePersistenceService _framePersistanceService;


        public AttemptExport(
            IAppSettingsService appSettingsService,
            IFramePersistenceService framePersistenceService)
        {
            _appSettingsService = appSettingsService;
            _framePersistanceService = framePersistenceService;
        }

        public async Task ExportAttempt(AttemptEntity attempt, AthleteEntity athlete)
        {
            string filename = $"[{(athlete.Bib.ToString() ?? "----")}]-{athlete.Name}-AttemptNumber {attempt.AttemptNumber}-{attempt.Timestamp}.jpeg";
            string exportDir = Path.Combine(_appSettingsService.CurrentSettings.BaseDirectory, "Attempt-Export");
            string exportPath = Path.Combine(exportDir, filename);

            byte[] jpegBytes = (await _framePersistanceService.ReadFrameJpegAsync(attempt.FrameNumber))?.JpegBytes
                ?? throw new Exception("Frame für AttemptExport nicht vorhanden!");

            await File.WriteAllBytesAsync(exportPath, jpegBytes);
        }
    }
}
