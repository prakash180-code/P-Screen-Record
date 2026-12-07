namespace PScreenRecord.Capture.Services;

using System.Diagnostics;
using PScreenRecord.Core.Interfaces;
using PScreenRecord.Core.Models;

/// <summary>
/// Mixes microphone and system audio into one real-time 48 kHz stereo stream.
///
/// The mixer owns the recording clock: every tick it emits exactly as many samples as
/// the elapsed wall-clock time requires. Sources are converted once into the internal
/// format (48 kHz stereo float), summed with independent per-source gain and a peak
/// limiter, and only then converted to the 16-bit PCM that FFmpeg receives. Because the
/// output length follows the clock instead of the capture packet flow, audio cannot
/// drift away from video and no packets are zero-padded or truncated (which caused the
/// gated, distorted audio).
/// </summary>
public class AudioMixerService : IAudioMixerService, IDisposable
{
    public const int OutputSampleRate = AudioSampleConverter.OutputSampleRate;
    public const int OutputChannels = 2;

    private const int MaxBufferFrames = OutputSampleRate * 2;   // 2 s hard cap per source
    private const int KeepBufferFrames = OutputSampleRate / 4;  // after an overrun, keep 0.25 s
    private const int MaxChunkFrames = OutputSampleRate / 10;   // emit at most 100 ms per tick

    // Limiter: unity below the threshold, instant attack above it, slow release.
    private const float LimitThreshold = 0.97f;
    private const float LimiterReleasePerSample = 0.8f / OutputSampleRate;

    private sealed class SourceState
    {
        public readonly StereoFloatRing Ring = new(OutputSampleRate * 3 * OutputChannels);
        public AudioSampleConverter.Resampler? Resampler;
        public int SourceRate;

        public void ResetResampler(int rate)
        {
            if (Resampler == null || SourceRate != rate)
            {
                Resampler = new AudioSampleConverter.Resampler(rate);
                SourceRate = rate;
            }
        }
    }

    private readonly SourceState _microphone = new();
    private readonly SourceState _system = new();
    private readonly object _lock = new();

    private readonly Stopwatch _clock = new();
    private long _emittedFrames;
    private long _pausedTotalMs;
    private long _pausedAtMs;
    private bool _paused;
    private float _limiterGain = 1f;
    private float _microphoneGain = 1f;
    private float _systemGain = 1f;

    private CancellationTokenSource? _cts;
    private Task? _loop;
    private volatile bool _running;

    public event EventHandler<AudioFrame>? MixedAudioReady;

    /// <summary>Number of samples emitted because a source had not delivered data yet.</summary>
    public long UnderrunCount { get; private set; }

    /// <summary>Number of buffered frames discarded because a source ran ahead of the clock.</summary>
    public long OverrunDroppedFrames { get; private set; }

    /// <summary>Total 48 kHz stereo frames emitted since the last start.</summary>
    public long EmittedFrames => Interlocked.Read(ref _emittedFrames);

    /// <summary>Independent per-source levels. Values above 1 are allowed but may engage the limiter.</summary>
    public void SetGains(float microphoneGain, float systemGain)
    {
        lock (_lock)
        {
            _microphoneGain = Math.Max(0f, microphoneGain);
            _systemGain = Math.Max(0f, systemGain);
        }
    }

    public void AddMicrophoneAudio(AudioFrame frame) => Add(_microphone, frame);

    public void AddSystemAudio(AudioFrame frame) => Add(_system, frame);

    private void Add(SourceState source, AudioFrame frame)
    {
        if (!_running || frame.Data.Length == 0) return;

        int channels = frame.Channels > 0 ? frame.Channels : OutputChannels;
        int bits = frame.BitsPerSample > 0 ? frame.BitsPerSample : 16;
        int rate = frame.SampleRate > 0 ? frame.SampleRate : OutputSampleRate;

        int bytesPerSample = Math.Max(1, bits / 8);
        int frameBytes = bytesPerSample * channels;
        if (frameBytes <= 0) return;

        lock (_lock)
        {
            source.ResetResampler(rate);
            source.Resampler!.Process(frame.Data, channels, bits, frame.IsFloat, source.Ring.Write);

            if (source.Ring.FrameCount > MaxBufferFrames)
            {
                int drop = source.Ring.FrameCount - KeepBufferFrames;
                source.Ring.DropOldest(drop);
                OverrunDroppedFrames += drop;
            }
        }
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (_running) return;

        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _cts.Token.Register(StopAfterCancel);
        _running = true;

        lock (_lock)
        {
            // Discard anything captured while the window/encoder was starting so the
            // recording timeline starts empty and audio is aligned with the first video frame.
            _microphone.Ring.Clear();
            _system.Ring.Clear();
            _microphone.Resampler?.Reset();
            _system.Resampler?.Reset();
            _emittedFrames = 0;
            _pausedTotalMs = 0;
            _paused = false;
            _limiterGain = 1f;
            UnderrunCount = 0;
            OverrunDroppedFrames = 0;
            _clock.Restart();
        }

        _loop = Task.Run(() => MixLoopAsync(_cts.Token), _cts.Token);
        await Task.CompletedTask;
    }

    private void StopAfterCancel()
    {
        try { _running = false; } catch { }
    }

    public async Task StopAsync()
    {
        if (!_running && _loop == null) return;
        _running = false;
        try { _cts?.Cancel(); } catch { }
        if (_loop != null)
        {
            try { await _loop.ConfigureAwait(false); } catch (OperationCanceledException) { } catch { }
        }
        _loop = null;
        _cts?.Dispose();
        _cts = null;
        lock (_lock)
        {
            _microphone.Ring.Clear();
            _system.Ring.Clear();
        }
    }

    public void SetPaused(bool paused)
    {
        lock (_lock)
        {
            if (paused == _paused) return;
            if (paused)
            {
                _pausedAtMs = _clock.ElapsedMilliseconds;
                _paused = true;
            }
            else
            {
                _pausedTotalMs += _clock.ElapsedMilliseconds - _pausedAtMs;
                _paused = false;
            }

            // Audio captured around the pause boundary must not be replayed after resume.
            _microphone.Ring.Clear();
            _system.Ring.Clear();
        }
    }

    private async Task MixLoopAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(5));
        var mix = new float[MaxChunkFrames * OutputChannels];

        try
        {
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                long elapsedMs;
                lock (_lock)
                {
                    elapsedMs = (_paused ? _pausedAtMs : _clock.ElapsedMilliseconds) - _pausedTotalMs;
                }
                if (elapsedMs <= 0) continue;

                long targetFrames = elapsedMs * OutputSampleRate / 1000;
                long needed = targetFrames - Interlocked.Read(ref _emittedFrames);
                if (needed <= 0) continue;

                int frames = (int)Math.Min(needed, MaxChunkFrames);
                EmitBlock(frames, mix);
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
    }

    private void EmitBlock(int frames, float[] mix)
    {
        var data = new byte[frames * OutputChannels * 2];

        lock (_lock)
        {
            float gain = _limiterGain;
            float micGain = _microphoneGain;
            float sysGain = _systemGain;

            for (int i = 0; i < frames; i++)
            {
                if (!_microphone.Ring.TryRead(out float ml, out float mr))
                {
                    ml = mr = 0f;
                    UnderrunCount++;
                }
                if (!_system.Ring.TryRead(out float sl, out float sr))
                {
                    sl = sr = 0f;
                    UnderrunCount++;
                }

                // Sum (not average) so neither source is attenuated by a fixed amount.
                float l = ml * micGain + sl * sysGain;
                float r = mr * micGain + sr * sysGain;

                // Per-sample peak limiter. Normal material passes through at unity gain;
                // only samples that would leave the 16-bit range are tamed, so dynamics
                // and perceived loudness are preserved without hard clipping.
                float peak = Math.Max(Math.Abs(l), Math.Abs(r));
                if (peak > LimitThreshold)
                {
                    float required = LimitThreshold / peak;
                    if (required < gain) gain = required;
                }
                if (gain < 1f)
                    gain = Math.Min(1f, gain + LimiterReleasePerSample);

                int li = (int)Math.Round(l * gain * 32767f);
                int ri = (int)Math.Round(r * gain * 32767f);
                if (li > short.MaxValue) li = short.MaxValue; else if (li < short.MinValue) li = short.MinValue;
                if (ri > short.MaxValue) ri = short.MaxValue; else if (ri < short.MinValue) ri = short.MinValue;

                data[i * 4] = (byte)(li & 0xFF);
                data[i * 4 + 1] = (byte)((li >> 8) & 0xFF);
                data[i * 4 + 2] = (byte)(ri & 0xFF);
                data[i * 4 + 3] = (byte)((ri >> 8) & 0xFF);
            }

            _limiterGain = gain;
        }

        long startFrame = Interlocked.Read(ref _emittedFrames);
        Interlocked.Add(ref _emittedFrames, frames);

        MixedAudioReady?.Invoke(this, new AudioFrame
        {
            Data = data,
            SampleRate = OutputSampleRate,
            Channels = OutputChannels,
            BitsPerSample = 16,
            IsFloat = false,
            Timestamp = startFrame * 1000 / OutputSampleRate
        });
    }

    public void Dispose()
    {
        StopAsync().GetAwaiter().GetResult();
    }
}
