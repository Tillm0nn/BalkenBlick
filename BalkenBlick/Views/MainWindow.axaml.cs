using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using BalkenBlick.ViewModels;
using System;
using System.Runtime.Versioning;

namespace BalkenBlick.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AddHandler(InputElement.KeyDownEvent, OnToggleButtonKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnToggleButtonKeyDown(object? sender, KeyEventArgs e)
    {
        System.Diagnostics.Debug.WriteLine($"Gedrückte Taste: {e.Key}");

        if (e.Key == Key.CapsLock)
        {
            FollowTailToggleButton.IsChecked = !FollowTailToggleButton.IsChecked;
            e.Handled = true; // Mark the event as handled to prevent further processing
        }

        if (e.Key == Key.A && e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            RecordingToggleButton.IsChecked = !RecordingToggleButton.IsChecked;
        }

        if (e.Key == Key.P && e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            PreviewToggleButton.IsChecked = !PreviewToggleButton.IsChecked;
        }

        if (e.Key == Key.OemPlus)
        {
            // 1. Hole das MainViewModel aus dem DataContext des Fensters
            if (DataContext is MainViewModel mainVm)
            {
                // 2. Prüfe, ob ein Athlet ausgewählt ist
                var selectedAthlete = mainVm.AthleteVm.SelectedAthlete;
                if (selectedAthlete != null)
                {
                    // 3. Rufe die Methode auf der Instanz des Sub-ViewModels auf
                    mainVm.AthleteVm.AddAttempt(selectedAthlete);
                }
            }

            e.Handled = true;
        }
    }
}