namespace PScreenRecord.Core.Interfaces;

using PScreenRecord.Core.Models;

public interface IScreenCaptureService : IDisposable
{
    event EventHandler<VideoFrame>? FrameCaptured;
    event EventHandler<Exception>? ErrorOccurred;
    bool IsCapturing { get; }
    Task InitializeAsync(RecordingConfiguration config);
    Task StartCaptureAsync(CancellationToken cancellationToken);
    Task StopCaptureAsync();
    IEnumerable<DisplayInfo> GetDisplays();
}

public interface IMicrophoneCaptureService : IDisposable
{
    event EventHandler<AudioFrame>? AudioCaptured;
    event EventHandler<Exception>? ErrorOccurred;
    bool IsCapturing { get; }
    IEnumerable<AudioDeviceInfo> GetDevices();
    Task InitializeAsync(AudioDeviceInfo device, CancellationToken cancellationToken);
    Task StartCaptureAsync(CancellationToken cancellationToken);
    Task StopCaptureAsync();
}

public interface ISystemAudioCaptureService : IDisposable
{
    event EventHandler<AudioFrame>? AudioCaptured;
    event EventHandler<Exception>? ErrorOccurred;
    bool IsCapturing { get; }
    Task InitializeAsync(CancellationToken cancellationToken);
    Task StartCaptureAsync(CancellationToken cancellationToken);
    Task StopCaptureAsync();
}

public interface IAudioMixerService : IDisposable
{
    event EventHandler<AudioFrame>? MixedAudioReady;
    void AddMicrophoneAudio(AudioFrame frame);
    void AddSystemAudio(AudioFrame frame);
    Task StartAsync(CancellationToken cancellationToken);
    Task StopAsync();

    /// <summary>Stops/resumes the mixer clock. Paused time is excluded from the output.</summary>
    void SetPaused(bool paused);

    /// <summary>Independent per-source levels applied before mixing.</summary>
    void SetGains(float microphoneGain, float systemGain);
}

public interface IFFmpegService : IDisposable
{
    event EventHandler<string>? LogMessage;
    event EventHandler<Exception>? ErrorOccurred;
    bool IsEncoding { get; }
    Task InitializeAsync(string outputPath, RecordingConfiguration config);
    Task StartEncodingAsync();
    Task SendVideoFrameAsync(VideoFrame frame);
    Task SendAudioFrameAsync(AudioFrame frame);
    Task FinalizeAsync(CancellationToken cancellationToken);
    Task StopAsync();
}

public interface IRecordingPipeline
{
    event EventHandler<RecordingState>? StateChanged;
    event EventHandler<TimeSpan>? DurationChanged;
    event EventHandler<string>? ErrorOccurred;
    event EventHandler<string>? RecordingCompleted;
    RecordingState State { get; }
    TimeSpan Duration { get; }
    Task StartRecordingAsync(RecordingConfiguration config, CancellationToken cancellationToken);
    Task PauseRecordingAsync();
    Task ResumeRecordingAsync();
    Task StopRecordingAsync(CancellationToken cancellationToken);
}

public interface IDeviceEnumerator
{
    IEnumerable<AudioDeviceInfo> GetMicrophoneDevices();
    IEnumerable<DisplayInfo> GetDisplays();
}
