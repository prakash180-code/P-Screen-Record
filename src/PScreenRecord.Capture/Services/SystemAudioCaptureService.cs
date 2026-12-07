namespace PScreenRecord.Capture.Services;

using NAudio.CoreAudioApi;
using NAudio.Wave;
using PScreenRecord.Core.Interfaces;
using PScreenRecord.Core.Models;

public class SystemAudioCaptureService : ISystemAudioCaptureService, IDisposable
{
    private WasapiLoopbackCapture? _capture;
    private WaveFormat? _waveFormat;
    private bool _isCapturing;
    private readonly object _lock = new();

    public event EventHandler<AudioFrame>? AudioCaptured;
    public event EventHandler<Exception>? ErrorOccurred;
    public bool IsCapturing => _isCapturing;

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
    }

    public async Task StartCaptureAsync(CancellationToken cancellationToken)
    {
        if (_isCapturing) return;

        lock (_lock)
        {
            if (_isCapturing) return;

            try
            {
                using var enumerator = new MMDeviceEnumerator();
                var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);

                _capture = new WasapiLoopbackCapture(device);
                _waveFormat = _capture.WaveFormat;

                _capture.DataAvailable += OnDataAvailable;
                _capture.RecordingStopped += OnRecordingStopped;

                _capture.StartRecording();
                _isCapturing = true;
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke(this, ex);
                throw;
            }
        }

        await Task.CompletedTask;
    }

    public async Task StopCaptureAsync()
    {
        lock (_lock)
        {
            if (!_isCapturing) return;
            _isCapturing = false;
            _capture?.StopRecording();
            _capture?.Dispose();
            _capture = null;
            _waveFormat = null;
        }

        await Task.CompletedTask;
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (!_isCapturing) return;
        // Silent loopback packets arrive with zero bytes. They are intentionally ignored:
        // the mixer fills silence from its own clock, so audio never starves or stretches.
        if (_waveFormat == null || e.BytesRecorded <= 0) return;

        try
        {
            var data = new byte[e.BytesRecorded];
            Buffer.BlockCopy(e.Buffer, 0, data, 0, e.BytesRecorded);

            AudioFormatInfo.Resolve(_waveFormat, out int rate, out int channels, out int bits, out bool isFloat);
            AudioCaptured?.Invoke(this, new AudioFrame
            {
                Data = data,
                SampleRate = rate,
                Channels = channels,
                BitsPerSample = bits,
                IsFloat = isFloat,
                Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
        }
        catch (Exception ex)
        {
            ErrorOccurred?.Invoke(this, ex);
        }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception != null)
        {
            ErrorOccurred?.Invoke(this, e.Exception);
        }
    }

    public void Dispose()
    {
        StopCaptureAsync().Wait();
    }
}
