using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using BalkenBlick.Models;
using BalkenBlick.Persistence;
using BalkenBlick.Services;
using BalkenBlick.Services.Image;
using BalkenBlick.Services.Settings;
using BalkenBlick.ViewModels;
using BalkenBlick.Views;
using Microsoft.Extensions.DependencyInjection;
using System;
using OpenCvSharp;
using System.Threading.Channels;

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
        collection.AddSingleton<ICameraService, CameraService>();
        collection.AddSingleton<IEventService, EventService>();
        collection.AddSingleton<IEventFrameSessionService, EventFrameSessionService>();
        collection.AddSingleton<IAthleteService, AthleteService>();
        collection.AddDbContextFactory<EventDbContext>();
        //collection.AddTransient<IDialogService, DialogService>();

        collection.AddSingleton<IFramePipelineSerivce, FramePipelineService>();
        collection.AddSingleton<IFrameModelPoolService, FrameModelPoolService>();
        //collection.AddSingleton<IFrameCaptureService, FrameCaptureService>(); // DECOY
        
        collection.AddSingleton<ICaptureService, CaptureService>();

        //Capture Backend
        if (OperatingSystem.IsWindows()) collection.AddSingleton<ICaptureServiceBackend, WindowsDirectShowCaptureBackend>();
        else throw new Exception("OS not Supported");
        
        collection.AddKeyedSingleton<Channel<PooledRawFrame>>("CaptureBackendToCapture", (sp, key) =>
        {
            return Channel.CreateBounded<PooledRawFrame>(
            new BoundedChannelOptions(1)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleWriter = true,
                SingleReader = true
            },
            itemDropped: droppedFrame =>
            {
                droppedFrame.ReturnToPool();
            });
        });
        collection.AddKeyedSingleton<ChannelWriter<PooledRawFrame>>("CaptureBackendToCapture", (sp, key) =>
            sp.GetRequiredKeyedService<Channel<PooledRawFrame>>("CaptureBackendToCapture").Writer);
        collection.AddKeyedSingleton<ChannelReader<PooledRawFrame>>("CaptureBackendToCapture", (sp, key) =>
            sp.GetRequiredKeyedService<Channel<PooledRawFrame>>("CaptureBackendToCapture").Reader);


        //Channel von FrameCaptureService zu FrameMotionDetectionService
        collection.AddKeyedSingleton<Channel<FrameModel>>("CaptureToMotion", (sp, key) =>
            Channel.CreateBounded<FrameModel>(new BoundedChannelOptions(10)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleWriter = true,
                SingleReader = true
            }));
        collection.AddKeyedSingleton<ChannelWriter<FrameModel>>("CaptureToMotion", (sp, key) =>
            sp.GetRequiredKeyedService<Channel<FrameModel>>("CaptureToMotion").Writer);
        collection.AddKeyedSingleton<ChannelReader<FrameModel>>("CaptureToMotion", (sp, key) =>
            sp.GetRequiredKeyedService<Channel<FrameModel>>("CaptureToMotion").Reader);

        collection.AddKeyedSingleton<Channel<FrameModel>>("CaptureToPreview", (sp, key) =>
            Channel.CreateBounded<FrameModel>(new BoundedChannelOptions(10)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleWriter = true,
                SingleReader = true
            }));
        collection.AddKeyedSingleton<ChannelWriter<FrameModel>>("CaptureToPreview", (sp, key) =>
            sp.GetRequiredKeyedService<Channel<FrameModel>>("CaptureToPreview").Writer);
        collection.AddKeyedSingleton<ChannelReader<FrameModel>>("CaptureToPreview", (sp, key) =>
            sp.GetRequiredKeyedService<Channel<FrameModel>>("CaptureToPreview").Reader);


        collection.AddSingleton<IFrameMotionDetectionService, FrameMotionDetectionService>();
        //Channel von FrameMotionDetectionService zu FrameIndexingService
        collection.AddKeyedSingleton<Channel<FrameModel>>("MotionToIndexing", (sp, key) =>
            Channel.CreateBounded<FrameModel>(new BoundedChannelOptions(10)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleWriter = true,
                SingleReader = true
            }));
        collection.AddKeyedSingleton<ChannelWriter<FrameModel>>("MotionToIndexing", (sp, key) =>
            sp.GetRequiredKeyedService<Channel<FrameModel>>("MotionToIndexing").Writer);
        collection.AddKeyedSingleton<ChannelReader<FrameModel>>("MotionToIndexing", (sp, key) =>
            sp.GetRequiredKeyedService<Channel<FrameModel>>("MotionToIndexing").Reader);
        collection.AddSingleton<IFrameIndexingService, FrameIndexingService>();
        //Channel von FrameIndexingService zu FrameRamBuffer
        collection.AddKeyedSingleton<Channel<FrameModel>>("IndexingToRamBuffer", (sp, key) =>
            Channel.CreateBounded<FrameModel>(new BoundedChannelOptions(10)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleWriter = true,
                SingleReader = true
            }));
        collection.AddKeyedSingleton<ChannelWriter<FrameModel>>("IndexingToRamBuffer", (sp, key) =>
            sp.GetRequiredKeyedService<Channel<FrameModel>>("IndexingToRamBuffer").Writer);
        collection.AddKeyedSingleton<ChannelReader<FrameModel>>("IndexingToRamBuffer", (sp, key) =>
            sp.GetRequiredKeyedService<Channel<FrameModel>>("IndexingToRamBuffer").Reader);
        //Channel von FrameIndexingService zu FramePersistanceSerivce
        collection.AddKeyedSingleton<Channel<FrameModel>>("IndexingToPersistance", (sp, key) =>
            Channel.CreateBounded<FrameModel>(new BoundedChannelOptions(10)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleWriter = true,
                SingleReader = true
            }));
        collection.AddKeyedSingleton<ChannelWriter<FrameModel>>("IndexingToPersistance", (sp, key) =>
            sp.GetRequiredKeyedService<Channel<FrameModel>>("IndexingToPersistance").Writer);
        collection.AddKeyedSingleton<ChannelReader<FrameModel>>("IndexingToPersistance", (sp, key) =>
            sp.GetRequiredKeyedService<Channel<FrameModel>>("IndexingToPersistance").Reader);
        //Channel von FrameIndexingService zu DisplayService
        collection.AddKeyedSingleton<Channel<FrameModel>>("IndexingToDisplay", (sp, key) =>
            {
                var poolService = sp.GetRequiredService<IFrameModelPoolService>();

                return Channel.CreateBounded<FrameModel>(
                new BoundedChannelOptions(1)
                {
                    FullMode = BoundedChannelFullMode.DropOldest,
                    SingleWriter = true,
                    SingleReader = true
                },
                itemDropped: droppedFrame =>
                {
                    poolService.ReturnFrameModel(droppedFrame);
                });
        });
        collection.AddKeyedSingleton<ChannelWriter<FrameModel>>("IndexingToDisplay", (sp, key) =>
            sp.GetRequiredKeyedService<Channel<FrameModel>>("IndexingToDisplay").Writer);
        collection.AddKeyedSingleton<ChannelReader<FrameModel>>("IndexingToDisplay", (sp, key) =>
            sp.GetRequiredKeyedService<Channel<FrameModel>>("IndexingToDisplay").Reader);
        collection.AddSingleton<IFramePersistenceService, FramePersistenceService>();
        collection.AddSingleton<IDisplayService, DisplayService>();
        collection.AddSingleton<IAttemptExport, AttemptExport>();
        collection.AddSingleton<ILogService, LogService>();

        // ViewModels registrieren (damit der DI-Container den IEventService automatisch übergibt)
        collection.AddTransient<AthleteViewModel>();

        collection.AddTransient<CameraPreviewViewModel>();

        collection.AddSingleton<CameraViewModel>();
        collection.AddTransient<CameraSelectorViewModel>();
        collection.AddTransient<CameraSettingsViewModel>();
        collection.AddTransient<Func<CameraSelectorViewModel>>(sp =>
            () => sp.GetRequiredService<CameraSelectorViewModel>());
        collection.AddTransient<Func<CameraSettingsViewModel>>(sp =>
            () => sp.GetRequiredService<CameraSettingsViewModel>());


        collection.AddSingleton<IDialogService>(sp =>
        {
            var dialogService = new DialogService();
            dialogService.RegisterWindow<CameraSelectorViewModel, CameraSelectorWindow>();
            dialogService.RegisterWindow<CameraSettingsViewModel, CameraSettingsWindow>();
            return dialogService;
        });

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