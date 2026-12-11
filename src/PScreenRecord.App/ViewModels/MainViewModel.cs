namespace PScreenRecord.App.ViewModels;

using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using PScreenRecord.Core.Interfaces;
using PScreenRecord.Core.Models;
using PScreenRecord.App.Views;
using Microsoft.Extensions.DependencyInjection;

public class MainViewModel : ViewModelBase
{
    private readonly HomeViewModel _home;
    private ViewModelBase _currentView = null!;
    private string _title = "P-Screen Record";
    private string _subtitle = "Screen & Audio Recorder";
    private bool _isRecording;
    private string _statusText = "Ready";
    private string _timerText = "00:00:00";
    private string _currentFileName = string.Empty;
    private FloatingControlView? _floatingWindow;
    private bool _floatingDismissed;
    private bool _closingFloatingProgrammatically;

    /// <summary>
    /// Display currently being captured. Used to place the floating controls on a different
    /// monitor so they never end up inside the recording.
    /// </summary>
    public DisplayInfo? RecordingDisplay { get; set; }

    public ViewModelBase CurrentView
    {
        get => _currentView;
        set => SetProperty(ref _currentView, value);
    }

    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    public string Subtitle
    {
        get => _subtitle;
        set => SetProperty(ref _subtitle, value);
    }

    public bool IsRecording
    {
        get => _isRecording;
        set => SetProperty(ref _isRecording, value);
    }

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public string TimerText
    {
        get => _timerText;
        set => SetProperty(ref _timerText, value);
    }

    public string CurrentFileName
    {
        get => _currentFileName;
        set => SetProperty(ref _currentFileName, value);
    }

    public ICommand NavHomeCommand { get; }
    public ICommand NavRecordingsCommand { get; }
    public ICommand NavSettingsCommand { get; }
    public ICommand NavAboutCommand { get; }
    public ICommand ShowFloatingCommand { get; }

    public MainViewModel()
    {
        NavHomeCommand = new RelayCommand(_ => NavigateHome());
        NavRecordingsCommand = new RelayCommand(_ => NavigateRecordings());
        NavSettingsCommand = new RelayCommand(_ => NavigateSettings());
        NavAboutCommand = new RelayCommand(_ => NavigateAbout());
        ShowFloatingCommand = new RelayCommand(_ => ShowFloatingControls());

        _home = new HomeViewModel(this);
        NavigateHome();
    }

    private void NavigateHome()
    {
        _home.RefreshDisplays();
        CurrentView = _home;
    }
    private void NavigateRecordings() => CurrentView = new RecordingsViewModel();
    private void NavigateSettings() => CurrentView = new SettingsViewModel();
    private void NavigateAbout() => CurrentView = new AboutViewModel();

    // Commands used by the floating control window; they target the same session.
    public Task StartRecordingAsync() => _home.StartRecordingAsync();
    public Task PauseRecordingAsync() => _home.PauseRecordingAsync();
    public Task ResumeRecordingAsync() => _home.ResumeRecordingAsync();
    public Task StopRecordingAsync() => _home.StopRecordingAsync();

    public void ShowFloatingControls()
    {
        var app = Application.Current;
        if (app != null && !app.Dispatcher.CheckAccess())
        {
            app.Dispatcher.BeginInvoke(new Action(ShowFloatingControls));
            return;
        }

        _floatingDismissed = false;
        if (_floatingWindow != null)
        {
            _floatingWindow.Activate();
            return;
        }

        var window = App.Services.GetRequiredService<FloatingControlView>();
        window.Closed += OnFloatingClosed;
        _floatingWindow = window;
        window.Show();
        PositionFloatingControls(window);
    }

    /// <summary>
    /// Places the floating window at the top-right of a monitor that is not being recorded.
    /// With two displays this is simply the other display; with more it picks the nearest
    /// display to the one being captured.
    /// </summary>
    private void PositionFloatingControls(FloatingControlView? window = null)
    {
        window ??= _floatingWindow;
        if (window == null) return;

        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;
        if (!GetWindowRect(handle, out var windowRect)) return;

        var display = ChooseFloatingDisplay();
        var area = GetWorkArea(display);
        var width = windowRect.Right - windowRect.Left;
        var height = windowRect.Bottom - windowRect.Top;

        var left = area.Right - width - FloatingMargin;
        var top = area.Top + FloatingMargin;

        // Keep the whole window inside the work area even on very small displays.
        left = Math.Max(area.Left + FloatingMargin, Math.Min(left, area.Right - width - FloatingMargin));
        top = Math.Max(area.Top + FloatingMargin, Math.Min(top, area.Bottom - height - FloatingMargin));

        SetWindowPos(handle, IntPtr.Zero, left, top, 0, 0,
            SwpNoSize | SwpNoZOrder | SwpNoActivate);
    }

    private DisplayInfo? ChooseFloatingDisplay()
    {
        List<DisplayInfo> displays;
        try
        {
            displays = App.Services.GetRequiredService<IDeviceEnumerator>().GetDisplays().ToList();
        }
        catch
        {
            return null;
        }

        if (displays.Count == 0) return null;

        var recordedName = RecordingDisplay?.DeviceName;
        if (string.IsNullOrWhiteSpace(recordedName))
            return displays.FirstOrDefault(d => d.IsPrimary) ?? displays[0];

        var recorded = displays.FirstOrDefault(d =>
            string.Equals(d.DeviceName, recordedName, StringComparison.OrdinalIgnoreCase)) ?? RecordingDisplay;

        var otherDisplays = displays
            .Where(d => !string.Equals(d.DeviceName, recordedName, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (otherDisplays.Count == 0) return recorded;
        if (otherDisplays.Count == 1 || recorded == null) return otherDisplays[0];

        var recordedCenterX = recorded.Left + recorded.Width / 2.0;
        var recordedCenterY = recorded.Top + recorded.Height / 2.0;
        return otherDisplays.OrderBy(d =>
        {
            var dx = d.Left + d.Width / 2.0 - recordedCenterX;
            var dy = d.Top + d.Height / 2.0 - recordedCenterY;
            return dx * dx + dy * dy;
        }).First();
    }

    private static NativeRect GetWorkArea(DisplayInfo? display)
    {
        var point = display == null
            ? new NativePoint { X = 0, Y = 0 }
            : new NativePoint
            {
                X = display.Left + display.Width / 2,
                Y = display.Top + display.Height / 2
            };
        var monitor = MonitorFromPoint(point, display == null ? MonitorDefaultToPrimary : MonitorDefaultToNearest);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info))
            return info.Work;

        if (display == null)
            return new NativeRect { Left = 0, Top = 0, Right = 1920, Bottom = 1080 };

        return new NativeRect
        {
            Left = display.Left,
            Top = display.Top,
            Right = display.Left + display.Width,
            Bottom = display.Top + display.Height
        };
    }

    private static bool IsWindowOnDisplay(Window window, DisplayInfo display)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero || !GetWindowRect(handle, out var rect)) return false;

        var centerX = (rect.Left + rect.Right) / 2.0;
        var centerY = (rect.Top + rect.Bottom) / 2.0;
        return centerX >= display.Left && centerX <= display.Left + display.Width &&
               centerY >= display.Top && centerY <= display.Top + display.Height;
    }

    private void OnFloatingClosed(object? sender, EventArgs e)
    {
        if (!_closingFloatingProgrammatically)
            _floatingDismissed = true; // user closed it: keep recording, don't pop it back up
        _floatingWindow = null;
    }

    private void CloseFloatingControls()
    {
        var app = Application.Current;
        if (app != null && !app.Dispatcher.CheckAccess())
        {
            app.Dispatcher.BeginInvoke(new Action(CloseFloatingControls));
            return;
        }

        if (_floatingWindow == null) return;
        _closingFloatingProgrammatically = true;
        try { _floatingWindow.Close(); }
        finally
        {
            _closingFloatingProgrammatically = false;
            _floatingWindow = null;
        }
    }

    public void UpdateRecordingStatus(bool recording, string status, string timer, string fileName)
    {
        var wasRecording = IsRecording;
        IsRecording = recording;
        StatusText = status;
        TimerText = timer;
        CurrentFileName = fileName;

        if (recording)
        {
            if (!wasRecording)
            {
                _floatingDismissed = false; // a new take may show the window again

                if (_floatingWindow == null)
                {
                    ShowFloatingControls();
                }
                else if (RecordingDisplay != null && IsWindowOnDisplay(_floatingWindow, RecordingDisplay))
                {
                    // The window is open but sits on the monitor being recorded. Move it to
                    // the other display instead of leaving it in the captured frame.
                    PositionFloatingControls();
                }
            }
            else if (_floatingWindow == null && !_floatingDismissed)
            {
                ShowFloatingControls();
            }
        }
        else
        {
            CloseFloatingControls();
        }
    }

    private const int FloatingMargin = 16;
    private const uint MonitorDefaultToPrimary = 1;
    private const uint MonitorDefaultToNearest = 2;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
}

public class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => _execute(parameter);

    /// <summary>Forces bound buttons to re-evaluate CanExecute immediately.</summary>
    public void RaiseCanExecuteChanged() => CommandManager.InvalidateRequerySuggested();
}
