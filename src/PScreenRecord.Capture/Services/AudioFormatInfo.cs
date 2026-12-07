namespace PScreenRecord.Capture.Services;

using NAudio.Wave;

/// <summary>
/// Resolves the real sample format of a WASAPI capture stream, including
/// WAVE_FORMAT_EXTENSIBLE where the effective tag lives in the sub-format GUID.
/// </summary>
public static class AudioFormatInfo
{
    public static void Resolve(WaveFormat format, out int sampleRate, out int channels, out int bitsPerSample, out bool isFloat)
    {
        sampleRate = format.SampleRate > 0 ? format.SampleRate : 48000;
        channels = format.Channels > 0 ? format.Channels : 2;
        bitsPerSample = format.BitsPerSample > 0 ? format.BitsPerSample : 16;
        isFloat = IsFloat(format);
    }

    public static bool IsFloat(WaveFormat format)
    {
        if (format.Encoding == WaveFormatEncoding.IeeeFloat) return true;
        if (format.Encoding != WaveFormatEncoding.Extensible) return false;

        if (format is WaveFormatExtensible extensible)
        {
            var bytes = extensible.SubFormat.ToByteArray();
            // The format tag is the first little-endian 16-bit field of the GUID.
            int tag = bytes[0] | (bytes[1] << 8);
            return tag == (int)WaveFormatEncoding.IeeeFloat;
        }

        return false;
    }
}
