namespace PScreenRecord.Capture.Services;

/// <summary>
/// Converts raw WASAPI capture buffers into the mixer's internal format
/// (48 kHz, stereo, 32-bit float). Handles IEEE float, 16/24/32/64-bit PCM,
/// mono/stereo/multichannel and arbitrary sample rates in one place.
/// </summary>
public static class AudioSampleConverter
{
    public const int OutputSampleRate = 48000;

    /// <summary>Decodes one sample to a float in the -1..1 range.</summary>
    public static float ReadSample(ReadOnlySpan<byte> data, int offset, int bitsPerSample, bool isFloat)
    {
        float value;
        switch (bitsPerSample)
        {
            case 8:
                value = (data[offset] - 128) / 128f;
                break;
            case 16:
                value = (short)(data[offset] | (data[offset + 1] << 8)) / 32768f;
                break;
            case 24:
            {
                int s = data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16);
                if ((s & 0x800000) != 0) s |= unchecked((int)0xFF000000);
                value = s / 8388608f;
                break;
            }
            case 32:
                if (isFloat)
                    value = BitConverter.ToSingle(data.Slice(offset, 4));
                else
                    value = BitConverter.ToInt32(data.Slice(offset, 4)) / 2147483648f;
                break;
            case 64:
                if (isFloat)
                    value = (float)BitConverter.ToDouble(data.Slice(offset, 8));
                else
                    value = (float)(BitConverter.ToInt64(data.Slice(offset, 8)) / 9223372036854775808.0);
                break;
            default:
                value = 0f;
                break;
        }

        // Guard against corrupt/over-unity float data without destroying normal dynamics.
        if (float.IsNaN(value) || float.IsInfinity(value)) return 0f;
        return Math.Clamp(value, -4f, 4f);
    }

    /// <summary>Decodes one interleaved frame to left/right.</summary>
    public static void ReadFrame(ReadOnlySpan<byte> data, int offset, int channels, int bitsPerSample, bool isFloat,
        out float left, out float right)
    {
        int bytesPerSample = Math.Max(1, bitsPerSample / 8);
        left = ReadSample(data, offset, bitsPerSample, isFloat);

        if (channels <= 1)
        {
            // Mono is duplicated to both channels (never discarded).
            right = left;
            return;
        }

        right = ReadSample(data, offset + bytesPerSample, bitsPerSample, isFloat);
    }

    /// <summary>
    /// Linear-interpolating streaming resampler from <paramref name="sourceRate"/> to 48 kHz.
    /// State is kept by the caller so buffers are contiguous and no samples are lost.
    /// </summary>
    public sealed class Resampler
    {
        private readonly double _step;
        private double _phase;
        private float _lastL, _lastR;
        private bool _started;

        public Resampler(int sourceRate)
        {
            _step = Math.Max(1, sourceRate) / (double)OutputSampleRate;
        }

        /// <summary>Reads a whole capture buffer and writes 48 kHz stereo frames to <paramref name="sink"/>.</summary>
        public void Process(ReadOnlySpan<byte> data, int channels, int bitsPerSample, bool isFloat,
            Action<float, float> sink)
        {
            int bytesPerSample = Math.Max(1, bitsPerSample / 8);
            int frameBytes = bytesPerSample * Math.Max(1, channels);
            if (frameBytes <= 0) return;

            int frames = data.Length / frameBytes;
            for (int i = 0; i < frames; i++)
            {
                ReadFrame(data, i * frameBytes, channels, bitsPerSample, isFloat, out float l, out float r);

                if (!_started)
                {
                    // Anchor on the first input frame; output begins with the next one.
                    _lastL = l;
                    _lastR = r;
                    _started = true;
                    continue;
                }

                while (_phase < 1.0)
                {
                    float t = (float)_phase;
                    sink(_lastL + (l - _lastL) * t, _lastR + (r - _lastR) * t);
                    _phase += _step;
                }

                _phase -= 1.0;
                _lastL = l;
                _lastR = r;
            }
        }

        public void Reset()
        {
            _phase = 0;
            _lastL = _lastR = 0;
            _started = false;
        }
    }
}
