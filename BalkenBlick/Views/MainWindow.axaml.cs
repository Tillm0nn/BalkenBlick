using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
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
        if (e.Key == Key.Tab)
        {
            FollowTailToggleButton.IsChecked = !FollowTailToggleButton.IsChecked;
            e.Handled = true; // Mark the event as handled to prevent further processing
        }
    }
}