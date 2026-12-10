using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MsBox.Avalonia;
using MsBox.Avalonia.Enums;
using BalkenBlick.Views;

namespace BalkenBlick.Services
{
    public interface IDialogService
    {
        Task<string?> ShowFolderPickerAsync(string title = "Ordner auswählen");
        Task ShowDialogAsync<TViewModel>(TViewModel viewModel, Action<Action>? bindClose = null)
                where TViewModel : class;
        Task ShowMessageAsync(string message, string title = "Fehler");

    }

    public class DialogService : IDialogService
    {
        private readonly Dictionary<Type, Func<Window>> _windowFactories = new();

        public void RegisterWindow<TViewModel, TWindow>()
        where TViewModel : class
        where TWindow : Window, new()
        {
            _windowFactories[typeof(TViewModel)] = () => new TWindow();
        }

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

        public async Task ShowDialogAsync<TViewModel>(TViewModel viewModel, Action<Action>? bindClose = null)
        where TViewModel : class
        {
            if (!_windowFactories.TryGetValue(typeof(TViewModel), out var createWindow))
                throw new InvalidOperationException($"Kein Window für {typeof(TViewModel).Name} registriert.");

            var desktop = Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
            var owner = desktop?.MainWindow;
            if (owner is null)
                return;

            var dialog = createWindow();
            dialog.DataContext = viewModel;

            // Ermöglicht es dem ViewModel (über CloseAction), das Window aus dem Code heraus zu schließen
            bindClose?.Invoke(() => dialog.Close());

            await dialog.ShowDialog(owner);
        }


        public async Task ShowMessageAsync(string message, string title = "Fehler")
        {
            var box = MessageBoxManager
                .GetMessageBoxStandard(title, message, ButtonEnum.Ok);

            await box.ShowWindowDialogAsync((Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow!);
        }
    }
}