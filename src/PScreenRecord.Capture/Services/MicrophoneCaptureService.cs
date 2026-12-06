namespace PScreenRecord.Capture.Services;

using System.Buffers;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using PScreenRecord.Core.Interfaces;
using PScreenRecord.Core.Models;

public class MicrophoneCaptureService : IMicrophoneCaptureService, IDisposable
{
    private WasapiCapture? _capture;
    private WaveFormat? _waveFormat;
    private AudioDeviceInfo? _device;
    private bool _isCapturing;
    private readonly object _lock = new();

    public event EventHandler<AudioFrame>? AudioCaptured;
    public event EventHandler<Exception>? ErrorOccurred;
    public bool IsCapturing => _isCapturing;

    public IEnumerable<AudioDeviceInfo> GetDevices()
    {
        using var enumerator = new MMDeviceEnumerator();
        foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
        {
            yield return new AudioDeviceInfo
            {
                Id = device.ID,
                Name = device.FriendlyName,
                IsDefault = device.ID == enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Multimedia).ID
            };
        }
    }

    public async Task InitializeAsync(AudioDeviceInfo device, CancellationToken cancellationToken)
    {
        _device = device;
        await Task.CompletedTask;
    }

    public async Task StartCaptureAsync(CancellationToken cancellationToken)
    {
        if (_isCapturing || _device == null) return;

        lock (_lock)
        {
            if (_isCapturing) return;

            try
            {
                using var enumerator = new MMDeviceEnumerator();
                var device = string.IsNullOrEmpty(_device.Id)
                    ? enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Multimedia)
                    : enumerator.GetDevice(_device.Id);

                _capture = new WasapiCapture(device);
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
            byte[] data;
            int sampleRate = _waveFormat?.SampleRate ?? 48000;
            int channels = _waveFormat?.Channels ?? 2;
            if (_waveFormat != null && _waveFormat.Encoding == WaveFormatEncoding.IeeeFloat)
            {
                int floatCount = e.BytesRecorded / 4;
                var shorts = new short[floatCount];
                for (int i = 0; i < floatCount; i++)
                {
                    float f = BitConverter.ToSingle(e.Buffer, i * 4);
                    f = Math.Clamp(f, -1f, 1f);
                    shorts[i] = (short)(f * short.MaxValue);
                }
                data = new byte[shorts.Length * 2];
                Buffer.BlockCopy(shorts, 0, data, 0, data.Length);
            }
            else
            {
                data = new byte[e.BytesRecorded];
                Array.Copy(e.Buffer, data, e.BytesRecorded);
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
