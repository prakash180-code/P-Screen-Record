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
                var device = string.IsNullOrEmpty(_device.Id) || _device.Id == "default"
                    ? enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Multimedia)
                    : TryGetDevice(enumerator, _device.Id)
                      ?? enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Multimedia);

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
        if (_waveFormat == null || e.BytesRecorded <= 0) return;

        try
        {
            // Pass the captured bytes through untouched together with their real format.
            // Conversion (float -> PCM, mono -> stereo, resampling) happens once, in the mixer.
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

    private static MMDevice? TryGetDevice(MMDeviceEnumerator enumerator, string id)
    {
        try { return enumerator.GetDevice(id); }
        catch { return null; }
    }

    public void Dispose()
    {
        StopCaptureAsync().Wait();
    }
}
