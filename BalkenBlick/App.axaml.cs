using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using BalkenBlick.Models;
using BalkenBlick.Persistence;
using BalkenBlick.Services;
using BalkenBlick.Services.Camera;
using BalkenBlick.Services.Camera.Interfaces;
using BalkenBlick.Services.Settings;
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
        collection.AddSingleton<IAppSettingsService, AppSettingsService>();
        collection.AddSingleton<IEventService, EventService>();
        collection.AddSingleton<IAthleteService, AthleteService>();
        collection.AddDbContextFactory<EventDbContext>();
        collection.AddTransient<IDialogService, DialogService>();

        collection.AddSingleton<IFramePipelineSerivce, FramePipelineService>();
        collection.AddSingleton<IFrameModelPoolService, FrameModelPoolService>();
        collection.AddSingleton<IFrameCaptureService, FrameCaptureService>();

        collection.AddSingleton<IFrameDisplayService, FrameDisplayService>();
        collection.AddSingleton<IMkvPlaybackService, MkvPlaybackService>();
        collection.AddTransient<Func<CameraDeviceInfo, ICameraPipelineService>>(provider => cameraDetails =>
        {
            return ActivatorUtilities.CreateInstance<CameraPipelineService>(provider, cameraDetails);
        });
        collection.AddSingleton<ILogService, LogService>();

        // ViewModels registrieren (damit der DI-Container den IEventService automatisch übergibt)
        collection.AddTransient<AthleteManagementViewModel>();

        collection.AddTransient<CameraPreviewViewModel>();
        collection.AddTransient<CameraRecordingViewModel>();

        collection.AddSingleton<CameraViewModel>();
        collection.AddTransient<CameraSelectorViewModel>();
        collection.AddTransient<CameraSettingsViewModel>();
        collection.AddTransient<NewEventInputViewModel>();
        collection.AddTransient<EventSettingsViewModel>();
        collection.AddTransient<MainViewModel>();

        // Container bauen
        Services = collection.BuildServiceProvider();

        // 2. Einstellungen laden, bevor das Hauptfenster angezeigt wird
        Services.GetRequiredService<ILogService>().LogAsync("Einstellungen werden geladen...").GetAwaiter().GetResult();
        Services.GetRequiredService<IAppSettingsService>().LoadSettingsAsync().GetAwaiter().GetResult(); // Warten, bis die Einstellungen geladen sind, bevor das Hauptfenster angezeigt wird
        Services.GetRequiredService<ILogService>().LogAsync("Einstellungen geladen.").GetAwaiter().GetResult();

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