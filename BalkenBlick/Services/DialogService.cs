using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using System.Linq;
using System.Threading.Tasks;

namespace BalkenBlick.Services
{
    public class DialogService : IDialogService
    {
        public async Task<string?> ShowFolderPickerAsync(string title = "Ordner auswählen")
        {
            // Das aktuelle Hauptfenster oder TopLevel ermitteln
            var desktop = Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
            var mainWindow = desktop?.MainWindow;

            if (mainWindow?.StorageProvider == null)
                return null;

            var folders = await mainWindow.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = title,
                AllowMultiple = false
            });

            if (folders.Count > 0)
            {
                // Konvertiert das IStorageFolder in einen lokalen Dateipfad (z. B. "C:\Events")
                return folders[0].TryGetLocalPath();
            }

            return null;
        }
    }
}