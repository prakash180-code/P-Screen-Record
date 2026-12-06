namespace PScreenRecord.Capture.Services;

using PScreenRecord.Core.Interfaces;
using PScreenRecord.Core.Models;

public class AudioMixerService : IAudioMixerService, IDisposable
{
    private readonly object _lock = new();
    private readonly Queue<AudioFrame> _micQueue = new();
    private readonly Queue<AudioFrame> _sysQueue = new();
    private bool _running;
    private Task? _mixTask;
    private CancellationTokenSource? _cts;
    private readonly object _queueLock = new();

    public event EventHandler<AudioFrame>? MixedAudioReady;

    public void AddMicrophoneAudio(AudioFrame frame)
    {
        lock (_queueLock)
        {
            _micQueue.Enqueue(frame);
        }
    }

    public void AddSystemAudio(AudioFrame frame)
    {
        lock (_queueLock)
        {
            _sysQueue.Enqueue(frame);
        }
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (_running) return;
        _running = true;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _mixTask = Task.Run(() => MixLoop(_cts.Token), _cts.Token);
        await Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        if (!_running) return;
        _running = false;
        _cts?.Cancel();
        if (_mixTask != null)
        {
            try { await _mixTask; } catch (OperationCanceledException) { } catch { }
        }
        _cts?.Dispose();
        _cts = null;
        _mixTask = null;
    }

    private void MixLoop(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            AudioFrame? micFrame = null;
            AudioFrame? sysFrame = null;

            lock (_queueLock)
            {
                if (_micQueue.Count > 0) micFrame = _micQueue.Dequeue();
                if (_sysQueue.Count > 0) sysFrame = _sysQueue.Dequeue();
            }

            if (micFrame != null || sysFrame != null)
            {
                var mixed = MixFrames(micFrame, sysFrame);
                if (mixed != null)
                {
                    MixedAudioReady?.Invoke(this, mixed);

                    // Pace output to real time. Without this, two out-of-phase sources cause the
                    // mixer to emit (and the encoder to store) roughly twice as much audio, which
                    // stretches the recording and desynchronizes A/V.
                    var frameMs = mixed.SampleRate > 0 && mixed.Channels > 0
                        ? mixed.Data.Length * 1000.0 / (mixed.SampleRate * mixed.Channels * 2)
                        : 0;
                    token.WaitHandle.WaitOne(Math.Max(1, (int)frameMs));
                    continue;
                }
            }

            // Small sleep to avoid spinning
            token.WaitHandle.WaitOne(5);
        }
    }

    private static AudioFrame? MixFrames(AudioFrame? mic, AudioFrame? sys)
    {
        if (mic == null && sys == null) return null;

        if (mic == null) return sys;
        if (sys == null) return mic;

        // Both present: mix by averaging samples (int16)
        var resultLen = Math.Max(mic.Data.Length, sys.Data.Length);
        var result = new byte[resultLen];

        for (int i = 0; i < resultLen; i += 2)
        {
            short m1 = 0, m2 = 0;
            if (i + 1 < mic.Data.Length)
                m1 = BitConverter.ToInt16(mic.Data, i);
            if (i + 1 < sys.Data.Length)
                m2 = BitConverter.ToInt16(sys.Data, i);

            // Average with clamping to prevent clipping
            int mixed = (m1 + m2) / 2;
            if (mixed > short.MaxValue) mixed = short.MaxValue;
            if (mixed < short.MinValue) mixed = short.MinValue;

            result[i] = (byte)(mixed & 0xFF);
            result[i + 1] = (byte)((mixed >> 8) & 0xFF);
        }

        return new AudioFrame
        {
            Data = result,
            SampleRate = mic.SampleRate,
            Channels = mic.Channels,
            Timestamp = Math.Max(mic.Timestamp, sys.Timestamp)
        };
    }

    public void Dispose()
    {
        StopAsync().Wait();
    }
}
