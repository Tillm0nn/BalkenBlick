using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using BalkenBlick.Models;
using BalkenBlick.Persistence;
using BalkenBlick.Services;
using BalkenBlick.Services.Camera;
using BalkenBlick.Services.Settings;
using BalkenBlick.ViewModels;
using BalkenBlick.Views;
using Microsoft.Extensions.DependencyInjection;
using System;
using OpenCvSharp;
using System.Threading.Channels;
using BalkenBlick.Services.Image;

namespace BalkenBlick;

public sealed class LazyResolver<T> : Lazy<T> where T : notnull
{
    public LazyResolver(IServiceProvider serviceProvider)
        : base(serviceProvider.GetRequiredService<T>)
    {
    }
}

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
        collection.AddSingleton<IAthleteService, AthleteService>();
        collection.AddDbContextFactory<EventDbContext>();
        //collection.AddTransient<IDialogService, DialogService>();

        collection.AddSingleton<IFramePipelineSerivce, FramePipelineService>();
        collection.AddSingleton<IFrameModelPoolService, FrameModelPoolService>();
        collection.AddSingleton<IFrameCaptureService, FrameCaptureService>(); // DECOY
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
        
        //Channel von CaptureToDisplayService zu DisplayService
        collection.AddKeyedSingleton<Channel<FrameModel>>("CaptureToDisplay", (sp, key) =>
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
        collection.AddKeyedSingleton<ChannelWriter<FrameModel>>("CaptureToDisplay", (sp, key) =>
            sp.GetRequiredKeyedService<Channel<FrameModel>>("CaptureToDisplay").Writer);
        collection.AddKeyedSingleton<ChannelReader<FrameModel>>("CaptureToDisplay", (sp, key) =>
            sp.GetRequiredKeyedService<Channel<FrameModel>>("CaptureToDisplay").Reader);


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
            dialogService.RegisterWindow<NewEventInputViewModel, EventInputWindow>();
            return dialogService;
        });

        collection.AddTransient<EventSettingsViewModel>();
        collection.AddTransient<NewEventInputViewModel>();
        collection.AddTransient<Func<NewEventInputViewModel>>(sp =>
            () => sp.GetRequiredService<NewEventInputViewModel>());
            
        collection.AddTransient<MainViewModel>();


        collection.AddTransient(typeof(Lazy<>), typeof(LazyResolver<>));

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