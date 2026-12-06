namespace PScreenRecord.Capture.Services;

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using PScreenRecord.Core.Interfaces;
using PScreenRecord.Core.Models;

public class ScreenCaptureService : IScreenCaptureService
{
    private const int WM_PRINT = 0x0317;
    private const int PW_CLIENTONLY = 0x00000001;

    private bool _isCapturing;
    private RecordingConfiguration _config = new();
    private CancellationTokenSource? _cts;
    private Task? _captureTask;

    public event EventHandler<VideoFrame>? FrameCaptured;
    public event EventHandler<Exception>? ErrorOccurred;
    public bool IsCapturing => _isCapturing;

    public IEnumerable<DisplayInfo> GetDisplays() => EnumerateDisplays();

    public async Task InitializeAsync(RecordingConfiguration config)
    {
        _config = config;
        await Task.CompletedTask;
    }

    public async Task StartCaptureAsync(CancellationToken cancellationToken)
    {
        if (_isCapturing) return;
        _isCapturing = true;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _captureTask = Task.Run(() => CaptureLoop(_cts.Token), _cts.Token);
        await Task.CompletedTask;
    }

    public async Task StopCaptureAsync()
    {
        if (!_isCapturing) return;
        _isCapturing = false;
        _cts?.Cancel();
        if (_captureTask != null)
        {
            try { await _captureTask; } catch (OperationCanceledException) { } catch { }
        }
        _cts?.Dispose();
        _cts = null;
        _captureTask = null;
    }

    private void CaptureLoop(CancellationToken token)
    {
        var interval = TimeSpan.FromMilliseconds(1000.0 / _config.FrameRate);
        var nextFrame = DateTime.UtcNow;

        while (!token.IsCancellationRequested)
        {
            try
            {
                var frame = CaptureFrame();
                if (frame != null)
                    FrameCaptured?.Invoke(this, frame);
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke(this, ex);
            }

            nextFrame = nextFrame.Add(interval);
            var delay = nextFrame - DateTime.UtcNow;
            if (delay > TimeSpan.Zero)
                token.WaitHandle.WaitOne(delay);
        }
    }

    private VideoFrame? CaptureFrame()
    {
        try
        {
            IntPtr hWnd = IntPtr.Zero;
            Rectangle bounds;

            if (_config.WindowHandle != IntPtr.Zero)
            {
                hWnd = _config.WindowHandle;
                var rect = new RECT();
                if (!GetWindowRect(hWnd, ref rect)) return null;
                bounds = new Rectangle(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
            }
            else
            {
                bounds = GetSelectedDisplayBounds();
            }

            if (bounds.Width <= 0 || bounds.Height <= 0) return null;

            // Always produce exactly the dimensions FFmpeg was told to read. The whole
            // monitor is scaled proportionally and letterboxed, never stretched or cropped.
            var targetWidth = MakeEven(_config.Width);
            var targetHeight = MakeEven(_config.Height);

            using var source = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppRgb);
            using (var sourceGraphics = Graphics.FromImage(source))
            {
                if (hWnd != IntPtr.Zero)
                {
                    var hdc = sourceGraphics.GetHdc();
                    try { PrintWindow(hWnd, hdc, PW_CLIENTONLY); }
                    finally { sourceGraphics.ReleaseHdc(hdc); }
                }
                else
                {
                    sourceGraphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
                }
            }

            using var canvas = new Bitmap(targetWidth, targetHeight, PixelFormat.Format32bppRgb);
            using (var g = Graphics.FromImage(canvas))
            {
                g.Clear(Color.Black); // letterbox / pillarbox colour
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.PixelOffsetMode = PixelOffsetMode.HighSpeed;
                g.SmoothingMode = SmoothingMode.None;
                g.CompositingMode = CompositingMode.SourceCopy;
                g.CompositingQuality = CompositingQuality.HighSpeed;
                var destination = CalculateFitRect(bounds.Width, bounds.Height, targetWidth, targetHeight);
                g.DrawImage(source, destination);
            }

            var data = BitmapToBytes(canvas);
            return new VideoFrame
            {
                Data = data,
                Width = targetWidth,
                Height = targetHeight,
                Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Resolves the configured monitor, falling back to the primary if it is gone.</summary>
    private Rectangle GetSelectedDisplayBounds()
    {
        var displays = EnumerateDisplays();

        DisplayInfo? selected = null;
        if (!string.IsNullOrWhiteSpace(_config.DisplayDeviceName))
        {
            selected = displays.FirstOrDefault(d =>
                string.Equals(d.DeviceName, _config.DisplayDeviceName, StringComparison.OrdinalIgnoreCase));
        }

        if (selected == null && _config.DisplayWidth > 0 && _config.DisplayHeight > 0)
        {
            selected = displays.FirstOrDefault(d =>
                d.Left == _config.DisplayLeft && d.Top == _config.DisplayTop &&
                d.Width == _config.DisplayWidth && d.Height == _config.DisplayHeight);
        }

        selected ??= displays.FirstOrDefault(d => d.IsPrimary) ?? displays.FirstOrDefault();

        if (selected != null)
            return new Rectangle(selected.Left, selected.Top, selected.Width, selected.Height);

        return new Rectangle(0, 0, _config.DisplayWidth > 0 ? _config.DisplayWidth : 1920,
            _config.DisplayHeight > 0 ? _config.DisplayHeight : 1080);
    }

    private static Rectangle CalculateFitRect(int srcW, int srcH, int targetW, int targetH)
    {
        if (srcW <= 0 || srcH <= 0) return new Rectangle(0, 0, targetW, targetH);

        var scale = Math.Min((double)targetW / srcW, (double)targetH / srcH);
        var width = Math.Clamp((int)Math.Round(srcW * scale), 1, targetW);
        var height = Math.Clamp((int)Math.Round(srcH * scale), 1, targetH);
        return new Rectangle((targetW - width) / 2, (targetH - height) / 2, width, height);
    }

    private static int MakeEven(int value) => value % 2 == 0 ? value : value + 1;

    private static byte[] BitmapToBytes(Bitmap bmp)
    {
        var width = bmp.Width;
        var height = bmp.Height;
        var rowBytes = width * 4;
        var data = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        try
        {
            var bytes = new byte[rowBytes * height];
            for (int y = 0; y < height; y++)
            {
                var row = data.Stride >= 0
                    ? IntPtr.Add(data.Scan0, y * data.Stride)
                    : IntPtr.Add(data.Scan0, (height - 1 - y) * -data.Stride);
                Marshal.Copy(row, bytes, y * rowBytes, rowBytes);
            }
            return bytes;
        }
        finally { bmp.UnlockBits(data); }
    }

    private static List<DisplayInfo> EnumerateDisplays()
    {
        var raw = new List<DisplayInfo>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, MonitorEnumProc, IntPtr.Zero);

        // Show the primary monitor first, then left-to-right / top-to-bottom.
        var ordered = raw
            .OrderByDescending(d => d.IsPrimary)
            .ThenBy(d => d.Left)
            .ThenBy(d => d.Top)
            .ToList();
        for (int i = 0; i < ordered.Count; i++)
            ordered[i].Index = i + 1;
        return ordered;

        bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT lprcMonitor, IntPtr dwData)
        {
            var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
            if (GetMonitorInfo(hMonitor, ref info))
            {
                raw.Add(new DisplayInfo
                {
                    DeviceName = info.szDevice,
                    Left = lprcMonitor.Left,
                    Top = lprcMonitor.Top,
                    Width = lprcMonitor.Right - lprcMonitor.Left,
                    Height = lprcMonitor.Bottom - lprcMonitor.Top,
                    IsPrimary = (info.dwFlags & 1) == 1
                });
            }
            return true;
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hWnd, ref RECT lpRect);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint nFlags);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc callback, IntPtr dwData);

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT lprcMonitor, IntPtr dwData);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    public void Dispose()
    {
        StopCaptureAsync().Wait();
    }
}
