using System.Threading.Tasks;

namespace BalkenBlick.Services
{
    public interface IDialogService
    {
        Task<string?> ShowFolderPickerAsync(string title = "Ordner auswählen");
    }
}