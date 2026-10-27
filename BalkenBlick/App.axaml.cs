using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using BalkenBlick.Services;
using BalkenBlick.ViewModels;
using BalkenBlick.Views;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace BalkenBlick;

public partial class App : Application
{
    // Eine globale Eigenschaft, um auf den ServiceProvider zuzugreifen (optional, aber praktisch)
    public static IServiceProvider? Services { get; private set; }
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // 1. Dependency Injection Container konfigurieren
        var collection = new ServiceCollection();

        // Services registrieren
        collection.AddTransient<IEventService, EventService>();
        collection.AddSingleton<IDialogService, DialogService>();
        collection.AddSingleton<IAppSettingsService, AppSettingsService>();

        // ViewModels registrieren (damit der DI-Container den IEventService automatisch übergibt)
        collection.AddTransient<MainViewModel>();
        collection.AddTransient<EventSettingsViewModel>();

        // Container bauen
        Services = collection.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var mainViewModel = Services.GetRequiredService<MainViewModel>();

            desktop.MainWindow = new MainWindow
            {
                DataContext = mainViewModel,
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}