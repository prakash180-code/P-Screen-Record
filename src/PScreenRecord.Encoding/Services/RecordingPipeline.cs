namespace PScreenRecord.Encoding.Services;

using PScreenRecord.Core.Interfaces;
using PScreenRecord.Core.Models;

public class RecordingPipeline : IRecordingPipeline, IDisposable
{
    private readonly IScreenCaptureService _screenCapture;
    private readonly IMicrophoneCaptureService _microphoneCapture;
    private readonly ISystemAudioCaptureService _systemAudioCapture;
    private readonly IAudioMixerService _audioMixer;
    private readonly IFFmpegService _ffmpeg;

    private RecordingState _state = RecordingState.Idle;
    private TimeSpan _duration;
    private DateTime _startTime;
    private bool _paused;
    private DateTime _pauseTime;
    private TimeSpan _pausedDuration;
    private readonly object _stateLock = new();
    private string _outputFileName = string.Empty;
    private string _lastOutputPath = string.Empty;
    private int _frameRate = 15;
    private long _framesSent;

    public event EventHandler<RecordingState>? StateChanged;
    public event EventHandler<TimeSpan>? DurationChanged;
    public event EventHandler<string>? ErrorOccurred;
    public event EventHandler<string>? RecordingCompleted;

    public RecordingState State
    {
        get { lock (_stateLock) return _state; }
        private set
        {
            lock (_stateLock)
            {
                if (_state != value)
                {
                    _state = value;
                    StateChanged?.Invoke(this, _state);
                }
            }
        }
    }

    public TimeSpan Duration
    {
        get { lock (_stateLock) return _duration; }
        private set
        {
            lock (_stateLock)
            {
                _duration = value;
                DurationChanged?.Invoke(this, _duration);
            }
        }
    }

    public RecordingPipeline(
        IScreenCaptureService screenCapture,
        IMicrophoneCaptureService microphoneCapture,
        ISystemAudioCaptureService systemAudioCapture,
        IAudioMixerService audioMixer,
        IFFmpegService ffmpeg)
    {
        _screenCapture = screenCapture;
        _microphoneCapture = microphoneCapture;
        _systemAudioCapture = systemAudioCapture;
        _audioMixer = audioMixer;
        _ffmpeg = ffmpeg;

        _screenCapture.FrameCaptured += OnVideoFrame;
        _audioMixer.MixedAudioReady += OnMixedAudio;
        _microphoneCapture.AudioCaptured += (s, f) => _audioMixer.AddMicrophoneAudio(f);
        _systemAudioCapture.AudioCaptured += (s, f) => _audioMixer.AddSystemAudio(f);
        _screenCapture.ErrorOccurred += (s, e) => ErrorOccurred?.Invoke(this, e.Message);
        _microphoneCapture.ErrorOccurred += (s, e) => ErrorOccurred?.Invoke(this, e.Message);
        _systemAudioCapture.ErrorOccurred += (s, e) => ErrorOccurred?.Invoke(this, e.Message);
        _ffmpeg.ErrorOccurred += (s, e) => ErrorOccurred?.Invoke(this, e.Message);
    }

    public async Task StartRecordingAsync(RecordingConfiguration config, CancellationToken cancellationToken)
    {
        if (State == RecordingState.Recording) return;

        _outputFileName = Path.GetFileName(config.OutputPath);
        _lastOutputPath = config.OutputPath;
        _frameRate = Math.Max(1, config.FrameRate);
        _framesSent = 0;
        Duration = TimeSpan.Zero;
        State = RecordingState.Recording;
        _startTime = DateTime.UtcNow;
        _pausedDuration = TimeSpan.Zero;
        _paused = false;

        await _screenCapture.InitializeAsync(config);
        await _screenCapture.StartCaptureAsync(cancellationToken);

        if (config.AudioSource == AudioSource.Microphone || config.AudioSource == AudioSource.Both)
        {
            var micDevice = new AudioDeviceInfo { Id = config.MicrophoneDeviceId, Name = "Microphone" };
            await _microphoneCapture.InitializeAsync(micDevice, cancellationToken);
            await _microphoneCapture.StartCaptureAsync(cancellationToken);
        }

        if (config.AudioSource == AudioSource.SystemAudio || config.AudioSource == AudioSource.Both)
        {
            await _systemAudioCapture.InitializeAsync(cancellationToken);
            await _systemAudioCapture.StartCaptureAsync(cancellationToken);
        }

        await _audioMixer.StartAsync(cancellationToken);
        await _ffmpeg.InitializeAsync(config.OutputPath, config);
        await _ffmpeg.StartEncodingAsync();

        _ = Task.Run(async () =>
        {
            try
            {
                while (State != RecordingState.Idle && State != RecordingState.Stopped && !cancellationToken.IsCancellationRequested)
                {
                    await Task.Delay(250, cancellationToken);
                    UpdateDuration();
                }
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
        }, cancellationToken);
    }

    public Task PauseRecordingAsync()
    {
        if (State != RecordingState.Recording || _paused) return Task.CompletedTask;
        _paused = true;
        _pauseTime = DateTime.UtcNow;
        State = RecordingState.Paused;
        return Task.CompletedTask;
    }

    public Task ResumeRecordingAsync()
    {
        if (State != RecordingState.Paused || !_paused) return Task.CompletedTask;
        _paused = false;
        _pausedDuration += DateTime.UtcNow - _pauseTime;
        State = RecordingState.Recording;
        return Task.CompletedTask;
    }

    public async Task StopRecordingAsync(CancellationToken cancellationToken)
    {
        if (State == RecordingState.Idle) return;

        try
        {
            State = RecordingState.Stopped;
            await _screenCapture.StopCaptureAsync();
            await _microphoneCapture.StopCaptureAsync();
            await _systemAudioCapture.StopCaptureAsync();
            await _audioMixer.StopAsync();
            await _ffmpeg.FinalizeAsync(cancellationToken);

            UpdateDuration();
            State = RecordingState.Idle;
            RecordingCompleted?.Invoke(this, _lastOutputPath);
        }
        catch (Exception ex)
        {
            ErrorOccurred?.Invoke(this, ex.Message);
            State = RecordingState.Idle;
        }
    }

    private void OnVideoFrame(object? sender, VideoFrame frame)
    {
        if (State != RecordingState.Recording || _paused) return;

        // Keep the video stream aligned to wall-clock time. If screen capture is slower
        // than the configured FPS, repeat the newest frame for the missed slots; if it is
        // faster, extra frames are skipped. Pauses are excluded from elapsed time.
        var elapsed = DateTime.UtcNow - _startTime - _pausedDuration;
        var intervalMs = 1000.0 / _frameRate;
        var target = (long)(elapsed.TotalMilliseconds / intervalMs) + 1;
        if (target > _framesSent + 4) target = _framesSent + 4; // cap bursts after a stall

        while (_framesSent < target)
        {
            _ = _ffmpeg.SendVideoFrameAsync(frame);
            _framesSent++;
        }
    }

    private void OnMixedAudio(object? sender, AudioFrame frame)
    {
        if (State != RecordingState.Recording || _paused) return;
        _ = _ffmpeg.SendAudioFrameAsync(frame);
    }

    private void UpdateDuration()
    {
        var now = DateTime.UtcNow;
        var elapsed = _paused
            ? (_pauseTime - _startTime - _pausedDuration)
            : (now - _startTime - _pausedDuration);
        if (elapsed > TimeSpan.Zero)
        {
            Duration = elapsed;
        }
    }

    public void Dispose()
    {
        _screenCapture.Dispose();
        _microphoneCapture.Dispose();
        _systemAudioCapture.Dispose();
        _audioMixer.Dispose();
        _ffmpeg.Dispose();
    }
}
