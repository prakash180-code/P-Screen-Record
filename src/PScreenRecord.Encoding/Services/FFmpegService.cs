namespace PScreenRecord.Encoding.Services;

using System.Diagnostics;
using System.IO.Pipes;
using PScreenRecord.Core.Interfaces;
using PScreenRecord.Core.Models;
using PScreenRecord.Infrastructure.Paths;

public class FFmpegService : IFFmpegService, IDisposable
{
    private Process? _process;
    private NamedPipeServerStream? _videoPipe;
    private NamedPipeServerStream? _audioPipe;
    private Task? _videoWriter;
    private Task? _audioWriter;
    private readonly object _lock = new();
    private readonly Queue<byte[]> _videoQueue = new();
    private readonly Queue<byte[]> _audioQueue = new();
    private readonly object _vqLock = new();
    private readonly object _aqLock = new();
    private volatile bool _isEncoding;
    private volatile bool _stopping;
    private bool _hasAudio;
    private string _outputPath = string.Empty;
    private string _finalOutputPath = string.Empty;
    private RecordingConfiguration _config = new();
    private CancellationTokenSource? _cts;

    public event EventHandler<string>? LogMessage;
    public event EventHandler<Exception>? ErrorOccurred;
    public bool IsEncoding => _isEncoding;

    public async Task InitializeAsync(string outputPath, RecordingConfiguration config)
    {
        _finalOutputPath = outputPath;
        _config = config;

        // Encode into a uniquely reserved temp file, then publish it atomically to the
        // final (also pre-reserved) path. This protects both temp and final recordings.
        try
        {
            Directory.CreateDirectory(AppPaths.TempRecordingFiles);
            _outputPath = UniquePath.Create(
                AppPaths.TempRecordingFiles,
                $"rec_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}",
                ".mp4");
        }
        catch
        {
            _outputPath = outputPath;
        }

        await Task.CompletedTask;
    }

    public async Task SendVideoFrameAsync(VideoFrame frame)
    {
        if (!_isEncoding) return;
        // Frames are already tightly packed BGRA; FFmpeg reads them as bgra directly.
        lock (_vqLock) { _videoQueue.Enqueue(frame.Data); }
        await Task.CompletedTask;
    }

    public async Task SendAudioFrameAsync(AudioFrame frame)
    {
        // Without an audio mapping there is no consumer for these packets; queueing them
        // would grow without bound for the whole recording.
        if (!_isEncoding || !_hasAudio) return;
        lock (_aqLock) { _audioQueue.Enqueue(frame.Data); }
        await Task.CompletedTask;
    }

    public async Task FinalizeAsync(CancellationToken cancellationToken)
    {
        await StopAsync();
    }

    public async Task StopAsync()
    {
        lock (_lock)
        {
            if (!_isEncoding) return;
            _isEncoding = false;
        }

        // Let the writers flush everything already queued into the pipes before we close them.
        // Closing early leaves frames in the managed queues and truncates the recording.
        _stopping = true;
        try { if (_videoWriter != null) await _videoWriter.WaitAsync(TimeSpan.FromSeconds(20)); } catch { }
        // EOF on the video pipe lets FFmpeg move on to draining the audio pipe, which unblocks the audio writer.
        try { _videoPipe?.Dispose(); } catch { }
        try { if (_audioWriter != null) await _audioWriter.WaitAsync(TimeSpan.FromSeconds(20)); } catch { }

        _cts?.Cancel();
        try { _audioPipe?.Dispose(); } catch { }

        // FFmpeg still has buffered input to encode once the pipes reach EOF; give it time to finish.
        try { if (_process != null && !_process.HasExited) _process.WaitForExit(30000); } catch { }
        try { _process?.Dispose(); } catch { }
        _process = null;
        _cts?.Dispose();
        _cts = null;

        PublishTempRecording();
        await Task.CompletedTask;
    }

    /// <summary>Atomically replaces the reserved destination with the finished temp file.</summary>
    private void PublishTempRecording()
    {
        if (string.IsNullOrEmpty(_outputPath) || string.IsNullOrEmpty(_finalOutputPath)) return;
        if (string.Equals(_outputPath, _finalOutputPath, StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            if (!File.Exists(_outputPath))
                return;

            var length = new FileInfo(_outputPath).Length;
            if (length <= 0)
            {
                TryDelete(_outputPath);
                TryDelete(_finalOutputPath);
                ErrorOccurred?.Invoke(this, new IOException("FFmpeg produced an empty recording."));
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(_finalOutputPath)!);

            // File.Replace is atomic on the same volume and also removes the temp file.
            try
            {
                if (File.Exists(_finalOutputPath))
                    File.Replace(_outputPath, _finalOutputPath, null, ignoreMetadataErrors: true);
                else
                    File.Move(_outputPath, _finalOutputPath);
            }
            catch
            {
                // Last resort: the destination was reserved by us as an empty placeholder.
                if (File.Exists(_finalOutputPath) && new FileInfo(_finalOutputPath).Length == 0)
                    File.Delete(_finalOutputPath);
                File.Move(_outputPath, _finalOutputPath, overwrite: false);
            }
        }
        catch (Exception ex)
        {
            ErrorOccurred?.Invoke(this, ex);
        }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    public async Task StartEncodingAsync()
    {
        lock (_lock)
        {
            if (_isEncoding) return;
            _isEncoding = true;
            _stopping = false;
        }

        // Reset per-session state so stale frames/pipes from a previous take are not reused.
        lock (_vqLock) _videoQueue.Clear();
        lock (_aqLock) _audioQueue.Clear();
        _videoWriter = null;
        _audioWriter = null;
        _audioPipe = null;

        var ffmpegPath = GetFfmpegPath();
        if (!File.Exists(ffmpegPath))
        {
            var ex = new FileNotFoundException($"FFmpeg not found at: {ffmpegPath}", ffmpegPath);
            ErrorOccurred?.Invoke(this, ex);
            throw ex;
        }

        var videoPipeName = "PSR_Video_" + Guid.NewGuid().ToString("N");
        var audioPipeName = "PSR_Audio_" + Guid.NewGuid().ToString("N");
        _videoPipe = new NamedPipeServerStream(videoPipeName, PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var hasAudio = _config.AudioSource != AudioSource.None;
        _hasAudio = hasAudio;
        if (hasAudio)
            _audioPipe = new NamedPipeServerStream(audioPipeName, PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

        var videoPath = @"\\.\pipe\" + videoPipeName;
        var audioPath = @"\\.\pipe\" + audioPipeName;

        var w = _config.Width;
        var h = _config.Height;
        // ensure even
        if (w % 2 != 0) w++;
        if (h % 2 != 0) h++;

        var args = new List<string>
        {
            "-y",
            "-f", "rawvideo", "-pixel_format", "bgra", "-video_size", $"{w}x{h}", "-framerate", _config.FrameRate.ToString(), "-i", videoPath,
        };
        if (hasAudio)
        {
            args.AddRange(new[]
            {
                "-f", "s16le", "-ar", "48000", "-ac", "2", "-i", audioPath,
                "-map", "0:v", "-map", "1:a",
            });
        }
        else
        {
            args.AddRange(new[] { "-map", "0:v" });
        }
        args.AddRange(new[]
        {
            "-c:v", "libx264", "-preset", "veryfast", "-crf", "23", "-pix_fmt", "yuv420p",
        });
        if (hasAudio)
            args.AddRange(new[] { "-c:a", "aac", "-b:a", $"{_config.AudioBitrateKbps}k" });
        args.Add(_outputPath);

        var psi = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            Arguments = string.Join(" ", args.Select(a => a.Contains(" ") ? $"\"{a}\"" : a)),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        _process = new Process { StartInfo = psi };
        _process.ErrorDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) LogMessage?.Invoke(this, e.Data); };
        _process.Start();
        _process.BeginErrorReadLine();

        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        _videoWriter = Task.Run(async () =>
        {
            await _videoPipe.WaitForConnectionAsync(ct);
            while (true)
            {
                byte[]? data = null;
                lock (_vqLock) { if (_videoQueue.Count > 0) data = _videoQueue.Dequeue(); }
                if (data != null)
                {
                    try { await _videoPipe.WriteAsync(data, 0, data.Length, ct); await _videoPipe.FlushAsync(ct); }
                    catch { break; }
                }
                else if (_stopping) break;
                else await Task.Delay(5, ct);
            }
        }, ct);

        if (hasAudio)
        {
            _audioWriter = Task.Run(async () =>
            {
                await _audioPipe!.WaitForConnectionAsync(ct);
                while (true)
                {
                    byte[]? data = null;
                    lock (_aqLock) { if (_audioQueue.Count > 0) data = _audioQueue.Dequeue(); }
                    if (data != null)
                    {
                        try { await _audioPipe!.WriteAsync(data, 0, data.Length, ct); await _audioPipe!.FlushAsync(ct); }
                        catch { break; }
                    }
                    else if (_stopping) break;
                    else await Task.Delay(5, ct);
                }
            }, ct);
        }

        await Task.CompletedTask;
    }

    private static string GetFfmpegPath()
    {
        var candidates = new[]
        {
            Path.Combine(AppPaths.Ffmpeg, "ffmpeg.exe"),
            Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe"),
        };
        foreach (var c in candidates) if (File.Exists(c)) return c;
        return candidates[0];
    }

    public void Dispose()
    {
        StopAsync().Wait();
    }
}
