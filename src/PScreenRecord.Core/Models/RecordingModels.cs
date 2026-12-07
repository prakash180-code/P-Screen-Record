namespace PScreenRecord.Core.Models;

public enum RecordingState
{
    Idle,
    Recording,
    Paused,
    Stopped
}

public enum AudioSource
{
    None,
    Microphone,
    SystemAudio,
    Both
}

public enum VideoQuality
{
    Low,
    Normal,
    High
}

public class RecordingConfiguration
{
    public int Width { get; set; } = 1280;
    public int Height { get; set; } = 720;
    public int FrameRate { get; set; } = 15;
    public int AudioBitrateKbps { get; set; } = 128;
    public VideoQuality Quality { get; set; } = VideoQuality.Normal;
    public AudioSource AudioSource { get; set; } = AudioSource.None;
    public bool CaptureMouseCursor { get; set; } = true;
    public string MicrophoneDeviceId { get; set; } = string.Empty;

    /// <summary>Mixer level applied to microphone samples before mixing (1.0 = unchanged).</summary>
    public float MicrophoneGain { get; set; } = 1f;

    /// <summary>Mixer level applied to system/loopback samples before mixing (1.0 = unchanged).</summary>
    public float SystemAudioGain { get; set; } = 1f;

    public string OutputPath { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;

    // Selected monitor identity and its real desktop bounds (may be negative / non-zero origin).
    public string DisplayDeviceName { get; set; } = string.Empty;
    public int DisplayLeft { get; set; }
    public int DisplayTop { get; set; }
    public int DisplayWidth { get; set; }
    public int DisplayHeight { get; set; }

    public string WindowTitle { get; set; } = string.Empty;
    public IntPtr WindowHandle { get; set; } = IntPtr.Zero;
}

public class AudioFrame
{
    public byte[] Data { get; set; } = Array.Empty<byte>();
    public int SampleRate { get; set; }
    public int Channels { get; set; }

    /// <summary>Bits per sample in <see cref="Data"/> (8, 16, 24, 32 or 64).</summary>
    public int BitsPerSample { get; set; } = 16;

    /// <summary>True when <see cref="Data"/> contains IEEE floating point samples.</summary>
    public bool IsFloat { get; set; }

    public long Timestamp { get; set; }
}

public class VideoFrame
{
    public byte[] Data { get; set; } = Array.Empty<byte>();
    public int Width { get; set; }
    public int Height { get; set; }
    public long Timestamp { get; set; }
}

public class RecordingInfo
{
    public string FileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public DateTime RecordedAt { get; set; }
    public TimeSpan Duration { get; set; }
    public long FileSizeBytes { get; set; }
}

public class AudioDeviceInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}

public class DisplayInfo
{
    public string DeviceName { get; set; } = string.Empty;
    public int Index { get; set; }
    public int Left { get; set; }
    public int Top { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public bool IsPrimary { get; set; }

    /// <summary>Text shown in the display picker, e.g. "Display 1 - Primary - 1920 x 1080".</summary>
    public string Label => Index > 0
        ? $"Display {Index}{(IsPrimary ? " - Primary" : string.Empty)} - {Width} x {Height}"
        : $"{DeviceName}{(IsPrimary ? " - Primary" : string.Empty)} - {Width} x {Height}";
}
