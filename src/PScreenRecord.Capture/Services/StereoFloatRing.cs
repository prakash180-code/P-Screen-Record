namespace PScreenRecord.Capture.Services;

/// <summary>Fixed-capacity ring buffer of interleaved stereo float frames.</summary>
internal sealed class StereoFloatRing
{
    private readonly float[] _buffer;
    private int _head;
    private int _count; // in floats

    public StereoFloatRing(int capacityFloats)
    {
        _buffer = new float[Math.Max(8, capacityFloats)];
    }

    public int FrameCount => _count / 2;
    public int CapacityFrames => _buffer.Length / 2;

    public void Write(float left, float right)
    {
        if (_count + 2 > _buffer.Length)
            DropOldest(1);

        int index = _head + _count;
        if (index >= _buffer.Length) index -= _buffer.Length;
        _buffer[index] = left;
        index++;
        if (index >= _buffer.Length) index = 0;
        _buffer[index] = right;
        _count += 2;
    }

    public bool TryRead(out float left, out float right)
    {
        if (_count < 2)
        {
            left = right = 0f;
            return false;
        }

        left = _buffer[_head];
        int second = _head + 1;
        if (second >= _buffer.Length) second = 0;
        right = _buffer[second];

        _head = second + 1;
        if (_head >= _buffer.Length) _head = 0;
        _count -= 2;
        return true;
    }

    public void DropOldest(int frames)
    {
        int floats = Math.Min(_count, frames * 2);
        _head += floats;
        if (_head >= _buffer.Length) _head %= _buffer.Length;
        _count -= floats;
    }

    public void Clear()
    {
        _head = 0;
        _count = 0;
    }
}
