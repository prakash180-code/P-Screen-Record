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

        try
        {
            // Loopback capture can deliver empty buffers when nothing is playing. Writing
            // no samples leaves FFmpeg's audio input starved, so emit matching silence to
            // keep the audio stream (and recording duration) alive.
            var bufferBytes = e.Buffer.Length;
            if (bufferBytes <= 0)
                bufferBytes = Math.Max(4, (_waveFormat?.AverageBytesPerSecond ?? 192000) / 10);

            byte[] data;
            if (_waveFormat != null && _waveFormat.Encoding == WaveFormatEncoding.IeeeFloat)
            {
                int floatCount = e.BytesRecorded > 0
                    ? e.BytesRecorded / 4
                    : Math.Max(1, bufferBytes / 4);
                var shorts = new short[floatCount];
                for (int i = 0; i < floatCount; i++)
                {
                    if (i * 4 + 3 < e.BytesRecorded)
                    {
                        float f = BitConverter.ToSingle(e.Buffer, i * 4);
                        f = Math.Clamp(f, -1f, 1f);
                        shorts[i] = (short)(f * short.MaxValue);
                    }
                    // else: leave 0 => silence
                }
                data = new byte[shorts.Length * 2];
                Buffer.BlockCopy(shorts, 0, data, 0, data.Length);
            }
            else
            {
                var length = e.BytesRecorded > 0 ? e.BytesRecorded : bufferBytes;
                data = new byte[length];
                if (e.BytesRecorded > 0) Array.Copy(e.Buffer, data, e.BytesRecorded);
            }

            AudioCaptured?.Invoke(this, new AudioFrame
            {
                Data = data,
                SampleRate = _waveFormat?.SampleRate ?? 48000,
                Channels = _waveFormat?.Channels ?? 2,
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
