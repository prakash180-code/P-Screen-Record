using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PScreenRecord.App.ViewModels;
using PScreenRecord.App.Views;
using PScreenRecord.Core.Interfaces;
using PScreenRecord.Capture.Services;
using PScreenRecord.Encoding.Services;
using PScreenRecord.Infrastructure.Services;

namespace PScreenRecord.App;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        var services = new ServiceCollection();

        services.AddLogging(builder => builder
            .SetMinimumLevel(LogLevel.Information));

        services.AddSingleton<ILoggingService, LoggingService>();
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<IRecordingHistoryService, RecordingHistoryService>();
        services.AddSingleton<IDeviceEnumerator, DeviceEnumerator>();

        services.AddSingleton<IScreenCaptureService, ScreenCaptureService>();
        services.AddSingleton<IMicrophoneCaptureService, MicrophoneCaptureService>();
        services.AddSingleton<ISystemAudioCaptureService, SystemAudioCaptureService>();
        services.AddSingleton<IAudioMixerService, AudioMixerService>();
        services.AddSingleton<IFFmpegService, FFmpegService>();
        services.AddSingleton<IRecordingPipeline, RecordingPipeline>();

        services.AddSingleton<MainWindow>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<FloatingControlViewModel>();
        // Transient: a closed WPF Window cannot be shown again. Each open gets a new window
        // while the view model (and its commands/state) stays shared.
        services.AddTransient<FloatingControlView>();

        Services = services.BuildServiceProvider();

        // Load persisted settings before any view model reads them.
        try
        {
            var settings = Services.GetRequiredService<ISettingsService>();
            Task.Run(() => settings.LoadAsync()).GetAwaiter().GetResult();
        }
        catch { }

        base.OnStartup(e);

        var mainWindow = Services.GetRequiredService<MainWindow>();
        mainWindow.Show();

        this.Exit += OnAppExit;
    }

    private void OnAppExit(object? sender, ExitEventArgs e)
    {
        try
        {
            var pipeline = Services.GetRequiredService<IRecordingPipeline>();
            if (pipeline.State == PScreenRecord.Core.Models.RecordingState.Recording ||
                pipeline.State == PScreenRecord.Core.Models.RecordingState.Paused)
            {
                _ = pipeline.StopRecordingAsync(new System.Threading.CancellationToken()).Wait(3000);
            }
        }
        catch { }
    }
}
