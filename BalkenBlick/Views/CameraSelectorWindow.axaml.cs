using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace BalkenBlick.Views
{
    public partial class CameraSelectorWindow : Window
    {
        public string? SelectedCamera { get; private set; }

        public CameraSelectorWindow(System.Collections.Generic.IEnumerable<string> cameras)
        {
            InitializeComponent();
            CameraListBox.ItemsSource = cameras;
        }

        private void Select_Click(object sender, RoutedEventArgs e)
        {
            SelectedCamera = CameraListBox.SelectedItem as string;
            Close(SelectedCamera); // Fenster schließen und Ergebnis zurückgeben
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            Close(null);
        }
    }
}