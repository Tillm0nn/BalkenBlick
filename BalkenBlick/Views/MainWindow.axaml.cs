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
    private bool _isImageDragging;
    private double _imageDragStartY;
    private double _imageDragStartOffset;

    public MainWindow()
    {
        InitializeComponent();
        Closed += OnClosed;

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

    private async void OnClosed(object? sender, EventArgs e)
    {
        if (DataContext is MainViewModel mainViewModel)
            await mainViewModel.CameraVm.DisposeAsync();
    }

    private async void OnToggleButtonKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[TIMELINE-KEY] {DateTime.Now:HH:mm:ss.fff} key={e.Key} modifiers={e.KeyModifiers} handled={e.Handled}");
        }

        if (e.Key == Key.Tab)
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

        if (e.Key == Key.OemPlus) // OemPlus is the '+' key on many keyboards
        {
            if (DataContext is MainViewModel mainVm && mainVm.AthleteVm != null)
            {
                await mainVm.AthleteVm.AddAttemptAsync();
            }

            e.Handled = true;
        }
    }

    private void OnImagePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not MainViewModel mainViewModel ||
            mainViewModel.CameraVm.ZoomFactor <= 1 ||
            !e.GetCurrentPoint(CameraImage).Properties.IsLeftButtonPressed)
        {
            return;
        }

        _isImageDragging = true;
        _imageDragStartY = e.GetPosition(CameraImage).Y;
        _imageDragStartOffset = mainViewModel.CameraVm.VerticalPanOffset;
        e.Pointer.Capture(CameraImage);
        e.Handled = true;
    }

    private void OnImagePointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_isImageDragging || DataContext is not MainViewModel mainViewModel)
            return;

        var zoomFactor = mainViewModel.CameraVm.ZoomFactor;
        var maxOffset = GetMaxVerticalPanOffset(mainViewModel.CameraVm.UiBitmap, zoomFactor);
        var offset = _imageDragStartOffset + e.GetPosition(CameraImage).Y - _imageDragStartY;
        mainViewModel.CameraVm.VerticalPanOffset = Math.Clamp(offset, -maxOffset, maxOffset);
        e.Handled = true;
    }

    private double GetMaxVerticalPanOffset(Avalonia.Media.Imaging.WriteableBitmap? bitmap, double zoomFactor)
    {
        var viewport = CameraImage.Bounds;
        if (bitmap is null || viewport.Width <= 0 || viewport.Height <= 0)
            return 0;

        var imageScale = Math.Min(
            viewport.Width / bitmap.PixelSize.Width,
            viewport.Height / bitmap.PixelSize.Height);
        var zoomedImageHeight = bitmap.PixelSize.Height * imageScale * zoomFactor;
        return Math.Max(0, (zoomedImageHeight - viewport.Height) / 2);
    }

    private void OnImagePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_isImageDragging)
            return;

        _isImageDragging = false;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    private void OnImagePointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        // Prüfen, ob das Recording-ViewModel aktiv ist
        if (DataContext is MainViewModel mainVm && mainVm.CameraVm != null)
        {
            // Delta.Y > 0 = Nach oben scrollen (zurück in der Historie / -1 Frame)
            // Delta.Y < 0 = Nach unten scrollen (vorwärts in Richtung Live / +1 Frame)
            int delta = e.Delta.Y > 0 ? -1 : 1;

            mainVm.CameraVm.StepFrames(delta);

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