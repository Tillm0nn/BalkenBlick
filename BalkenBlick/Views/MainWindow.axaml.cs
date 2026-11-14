using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using BalkenBlick.Models;
using BalkenBlick.ViewModels;
using System;
using System.Linq;
using System.Runtime.Versioning;

namespace BalkenBlick.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Fängt die Texteingabe ab und blockiert alles, was keine Ziffer ist
        BibSelectionBox.AddHandler(InputElement.TextInputEvent, (sender, e) =>
        {
            if (e.Text != null && !e.Text.All(char.IsDigit))
            {
                e.Handled = true; // Blockiert das Zeichen sofort!
            }
        }, RoutingStrategies.Tunnel);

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
                mainVm.AthleteVm.AddAttemptAsync();
            }

            e.Handled = true;
        }
    }

    private void OnImagePointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        // Prüfen, ob das Recording-ViewModel aktiv ist
        if (DataContext is MainViewModel mainVm && mainVm.CameraRecordingVm != null)
        {
            // Delta.Y > 0 = Nach oben scrollen (zurück in der Historie / -1 Frame)
            // Delta.Y < 0 = Nach unten scrollen (vorwärts in Richtung Live / +1 Frame)
            int delta = e.Delta.Y > 0 ? -1 : 1;

            mainVm.CameraRecordingVm.StepFrames(delta);

            // Event als behandelt markieren, damit es nicht vom Window weitergereicht wird
            e.Handled = true;
        }
    }

    private async void AthletesGrid_CellEditEnded(object? sender, DataGridCellEditEndedEventArgs e)
    {
        if (DataContext is not MainViewModel mainVm) return;
        await mainVm.AthleteVm.EditSelectedAthleteAsync();
    }
}