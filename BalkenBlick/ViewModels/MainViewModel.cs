using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;

namespace BalkenBlick.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    // Speicher für verfügbare Kameras
    [ObservableProperty]
    private ObservableCollection<string> availableCameras = new();


    [ObservableProperty]
    public partial string Greeting { get; set; } = "Welcome to Avalonia!";
}
