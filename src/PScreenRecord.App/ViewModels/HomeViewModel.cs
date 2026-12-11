namespace PScreenRecord.App.ViewModels;

using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Input;
using System.Diagnostics;
using PScreenRecord.Core.Interfaces;
using PScreenRecord.Core.Models;
using PScreenRecord.Infrastructure.Paths;
using PScreenRecord.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;

public class HomeViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly IRecordingPipeline _pipeline;
    private readonly ISettingsService _settings;
    private readonly IRecordingHistoryService _history;
    private readonly IDeviceEnumerator _devices;
    private CancellationTokenSource? _cts;
    private bool _isStarting;

    private string _statusText = "Ready";
    private string _timerText = "00:00:00";
    private string _fileNameText = string.Empty;
    private bool _isRecording;
    private bool _isPaused;
    private bool _micEnabled = true;
    private bool _sysAudioEnabled = true;
    private AudioDeviceInfo? _selectedMicDevice;    private string _resolution = "1280 x 720";
    private string _frameRate = "15";
    private string _quality = "Normal";
    private string _outputFolder = string.Empty;
    private ObservableCollection<AudioDeviceInfo> _micDevices = new();
    private ObservableCollection<DisplayInfo> _displays = new();
    private DisplayInfo? _selectedDisplay;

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

    public string FileNameText
    {
        get => _fileNameText;
        set => SetProperty(ref _fileNameText, value);
    }

    public bool IsRecording
    {
        get => _isRecording;
        set => SetProperty(ref _isRecording, value);
    }

    public bool IsPaused
    {
        get => _isPaused;
        set => SetProperty(ref _isPaused, value);
    }

    public bool MicEnabled
    {
        get => _micEnabled;
        set => SetProperty(ref _micEnabled, value);
    }

    public bool SysAudioEnabled
    {
        get => _sysAudioEnabled;
        set => SetProperty(ref _sysAudioEnabled, value);
    }

    public AudioDeviceInfo? SelectedMicDevice
    {
        get => _selectedMicDevice;
        set => SetProperty(ref _selectedMicDevice, value);
    }

    public string Resolution
    {
        get => _resolution;
        set => SetProperty(ref _resolution, value);
    }

    public string FrameRate
    {
        get => _frameRate;
        set => SetProperty(ref _frameRate, value);
    }

    public string Quality
    {
        get => _quality;
        set => SetProperty(ref _quality, value);
    }

    public string OutputFolder
    {
        get => _outputFolder;
        set => SetProperty(ref _outputFolder, value);
    }

    public ObservableCollection<AudioDeviceInfo> MicDevices
    {
        get => _micDevices;
        set => SetProperty(ref _micDevices, value);
    }

    public ObservableCollection<DisplayInfo> Displays
    {
        get => _displays;
        set => SetProperty(ref _displays, value);
    }

    public string[] QualityOptions { get; } = { "Low", "Normal", "High" };

    public DisplayInfo? SelectedDisplay
    {
        get => _selectedDisplay;
        set => SetProperty(ref _selectedDisplay, value);
    }

    public ICommand StartCommand { get; }
    public ICommand PauseCommand { get; }
    public ICommand ResumeCommand { get; }
    public ICommand StopCommand { get; }
    public ICommand BrowseFolderCommand { get; }
    public ICommand OpenOutputFolderCommand { get; }
    public ICommand ShowFloatingControlsCommand { get; }

    public HomeViewModel(MainViewModel main)
    {
        _main = main;
        _pipeline = App.Services.GetRequiredService<IRecordingPipeline>();
        _settings = App.Services.GetRequiredService<ISettingsService>();
        _history = App.Services.GetRequiredService<IRecordingHistoryService>();
        _devices = App.Services.GetRequiredService<IDeviceEnumerator>();

        _pipeline.StateChanged += OnStateChanged;
        _pipeline.DurationChanged += OnDurationChanged;
        _pipeline.ErrorOccurred += OnError;
        _pipeline.RecordingCompleted += OnRecordingCompleted;

        StartCommand = new RelayCommand(_ => _ = StartRecordingAsync(), _ => !IsRecording && !_isStarting);
        PauseCommand = new RelayCommand(_ => _ = PauseRecordingAsync(), _ => IsRecording && !IsPaused);
        ResumeCommand = new RelayCommand(_ => _ = ResumeRecordingAsync(), _ => IsPaused);
        StopCommand = new RelayCommand(_ => _ = StopRecordingAsync(), _ => IsRecording);
        BrowseFolderCommand = new RelayCommand(_ => BrowseFolder());
        OpenOutputFolderCommand = new RelayCommand(_ => OpenOutputFolder());
        ShowFloatingControlsCommand = new RelayCommand(_ => _main.ShowFloatingControls());

        _ = InitializeAsync();
        OutputFolder = string.IsNullOrEmpty(_settings.Settings.DefaultRecordingLocation)
            ? AppPaths.RecordingYearFolder(DateTime.Now.Year)
            : _settings.Settings.DefaultRecordingLocation;
        Resolution = $"{_settings.Settings.DefaultWidth} x {_settings.Settings.DefaultHeight}";
        FrameRate = _settings.Settings.DefaultFrameRate.ToString();
        MicEnabled = true;
        SysAudioEnabled = _settings.Settings.SystemAudioEnabled;
    }

    private Task InitializeAsync()
    {
        foreach (var d in _devices.GetMicrophoneDevices())
            MicDevices.Add(d);
        if (MicDevices.Count == 0)
            MicDevices.Add(new AudioDeviceInfo { Id = "default", Name = "Default Microphone" });
        SelectedMicDevice = MicDevices.FirstOrDefault();

        foreach (var d in _devices.GetDisplays())
            Displays.Add(d);
        if (Displays.Count == 0)
            Displays.Add(new DisplayInfo { Index = 1, Width = 1920, Height = 1080, IsPrimary = true });
        SelectedDisplay = Displays.FirstOrDefault(d => d.IsPrimary) ?? Displays.FirstOrDefault();
        return Task.CompletedTask;
    }

    /// <summary>Re-enumerates monitors, keeping the current selection when it still exists.</summary>
    public void RefreshDisplays()
    {
        var previousDevice = SelectedDisplay?.DeviceName;

        var available = _devices.GetDisplays().ToList();
        if (available.Count == 0)
            available.Add(new DisplayInfo { Index = 1, Width = 1920, Height = 1080, IsPrimary = true });

        Displays.Clear();
        foreach (var display in available)
            Displays.Add(display);

        SelectedDisplay = Displays.FirstOrDefault(d =>
                !string.IsNullOrEmpty(previousDevice) &&
                string.Equals(d.DeviceName, previousDevice, StringComparison.OrdinalIgnoreCase))
            ?? Displays.FirstOrDefault(d => d.IsPrimary)
            ?? Displays.FirstOrDefault();
    }

    public async Task StartRecordingAsync()
    {
        if (_isStarting) return;
        if (IsRecording) return;
        if (_pipeline.State is not (RecordingState.Idle or RecordingState.Stopped)) return;

        string? reservedPath = null;
        try
        {
            _isStarting = true;
            var cts = new CancellationTokenSource();
            _cts = cts;

            var outputPath = GetOutputFilePath();
            reservedPath = outputPath;

            // Check disk space (need at least 100 MB free)
            try
            {
                var root = Path.GetPathRoot(outputPath);
                if (root != null)
                {
                    var drive = new System.IO.DriveInfo(root);
                    if (drive.AvailableFreeSpace < 100 * 1024 * 1024)
                    {
                        StatusText = "Error: Insufficient disk space.";
                        reservedPath = null;
                        TryDeleteFile(outputPath);
                        _cts.Dispose();
                        _cts = null;
                        return;
                    }
                }
            }
            catch { }

            var micDeviceId = SelectedMicDevice?.Id;
            if (micDeviceId == "default") micDeviceId = string.Empty;

            var selectedDisplay = SelectedDisplay
                ?? Displays.FirstOrDefault(d => d.IsPrimary)
                ?? Displays.FirstOrDefault();

            var config = new RecordingConfiguration
            {
                Width = ParseInt(Resolution.Split('x')[0].Trim(), 1280),
                Height = ParseInt(Resolution.Split('x').Last().Trim(), 720),
                FrameRate = ParseInt(FrameRate, 15),
                AudioBitrateKbps = 128,
                Quality = ParseQuality(Quality),
                AudioSource = GetAudioSource(),
                MicrophoneDeviceId = micDeviceId ?? string.Empty,
                OutputPath = outputPath,
                CaptureMouseCursor = true,
                DisplayName = selectedDisplay?.DeviceName ?? string.Empty,
                DisplayDeviceName = selectedDisplay?.DeviceName ?? string.Empty,
                DisplayLeft = selectedDisplay?.Left ?? 0,
                DisplayTop = selectedDisplay?.Top ?? 0,
                DisplayWidth = selectedDisplay?.Width ?? 0,
                DisplayHeight = selectedDisplay?.Height ?? 0
            };

            Directory.CreateDirectory(Path.GetDirectoryName(config.OutputPath)!);

            // Remember which monitor is being captured so the floating controls can be
            // placed on a different display.
            _main.RecordingDisplay = selectedDisplay;

            await _pipeline.StartRecordingAsync(config, cts.Token);
            reservedPath = null; // ownership transferred to the encoder

            IsRecording = true;
            IsPaused = false;
            StatusText = "Recording";
            FileNameText = Path.GetFileName(config.OutputPath);
            _main.UpdateRecordingStatus(true, StatusText, TimerText, FileNameText);
        }
        catch (Exception ex)
        {
            if (reservedPath != null) TryDeleteFile(reservedPath);
            _main.RecordingDisplay = null;
            _cts?.Dispose();
            _cts = null;
            StatusText = $"Error: {ex.Message}";
        }
        finally
        {
            _isStarting = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public async Task PauseRecordingAsync()
    {
        await _pipeline.PauseRecordingAsync();
        IsPaused = true;
        StatusText = "Paused";
        _main.UpdateRecordingStatus(IsRecording, StatusText, TimerText, FileNameText);
        CommandManager.InvalidateRequerySuggested();
    }

    public async Task ResumeRecordingAsync()
    {
        await _pipeline.ResumeRecordingAsync();
        IsPaused = false;
        StatusText = "Recording";
        _main.UpdateRecordingStatus(IsRecording, StatusText, TimerText, FileNameText);
        CommandManager.InvalidateRequerySuggested();
    }

    public async Task StopRecordingAsync()
    {
        try
        {
            if (_cts != null)
            {
                await _pipeline.StopRecordingAsync(_cts.Token);
                _cts.Dispose();
                _cts = null;
            }
            else
            {
                await _pipeline.StopRecordingAsync(CancellationToken.None);
            }
        }
        catch (Exception ex)
        {
            StatusText = $"Error: {ex.Message}";
        }

        IsRecording = false;
        IsPaused = false;
        StatusText = "Ready";
        TimerText = "00:00:00";
        FileNameText = string.Empty;
        _main.RecordingDisplay = null;
        _main.UpdateRecordingStatus(false, StatusText, TimerText, FileNameText);
        CommandManager.InvalidateRequerySuggested();
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path) && new FileInfo(path).Length == 0)
                File.Delete(path);
        }
        catch { }
    }

    private void BrowseFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Select output folder",
            InitialDirectory = Directory.Exists(OutputFolder) ? OutputFolder : _settings.Settings.DefaultRecordingLocation
        };
        if (dialog.ShowDialog() != true) return;

        var installDrive = Path.GetPathRoot(Path.GetFullPath(AppPaths.InstallRoot));
        if (!string.Equals(Path.GetPathRoot(Path.GetFullPath(dialog.FolderName)), installDrive, StringComparison.OrdinalIgnoreCase))
        {
            StatusText = "Error: Recordings must stay on the E: drive.";
            return;
        }

        OutputFolder = dialog.FolderName;
        _settings.Settings.DefaultRecordingLocation = dialog.FolderName;
        _ = _settings.SaveAsync();
    }

    /// <summary>Opens the configured recording folder in Explorer on demand.</summary>
    private void OpenOutputFolder()
    {
        try
        {
            var folder = ResolveOutputFolder();
            Directory.CreateDirectory(folder);
            Process.Start("explorer.exe", $"\"{folder}\"");
        }
        catch (Exception ex)
        {
            StatusText = $"Error: {ex.Message}";
        }
    }

    private string ResolveOutputFolder() =>
        string.IsNullOrWhiteSpace(OutputFolder)
            ? AppPaths.RecordingYearFolder(DateTime.Now.Year)
            : OutputFolder;

    private void OnStateChanged(object? sender, RecordingState state)
    {
        IsRecording = state is RecordingState.Recording or RecordingState.Paused;
        IsPaused = state == RecordingState.Paused;
        StatusText = state switch
        {
            RecordingState.Recording => "Recording",
            RecordingState.Paused => "Paused",
            _ => "Ready"
        };
        if (state is RecordingState.Idle or RecordingState.Stopped)
            TimerText = "00:00:00";

        _main.UpdateRecordingStatus(IsRecording, StatusText, TimerText, FileNameText);
        CommandManager.InvalidateRequerySuggested();
    }

    private void OnDurationChanged(object? sender, TimeSpan duration)
    {
        TimerText = duration.ToString(@"hh\:mm\:ss");
        _main.UpdateRecordingStatus(IsRecording, StatusText, TimerText, FileNameText);
    }

    private void OnError(object? sender, string message)
    {
        StatusText = $"Error: {message}";
    }

    private void OnRecordingCompleted(object? sender, string filePath)
    {
        IsRecording = false;
        IsPaused = false;
        StatusText = "Completed";
        TimerText = "00:00:00";
        FileNameText = string.Empty;
        _main.UpdateRecordingStatus(false, StatusText, TimerText, FileNameText);

        try
        {
            var info = new RecordingInfo
            {
                FileName = Path.GetFileName(filePath),
                FilePath = filePath,
                RecordedAt = DateTime.Now,
                Duration = _pipeline.Duration,
                FileSizeBytes = new System.IO.FileInfo(filePath).Length
            };
            _history.Add(info);
        }
        catch { }
    }

    private static int ParseInt(string value, int defaultValue)
    {
        return int.TryParse(value, out var result) ? result : defaultValue;
    }

    private static VideoQuality ParseQuality(string quality) => quality switch
    {
        "Low" => VideoQuality.Low,
        "High" => VideoQuality.High,
        _ => VideoQuality.Normal
    };

    private AudioSource GetAudioSource()
    {
        if (MicEnabled && SysAudioEnabled) return AudioSource.Both;
        if (MicEnabled) return AudioSource.Microphone;
        if (SysAudioEnabled) return AudioSource.SystemAudio;
        return AudioSource.None;
    }

    private string GetOutputFilePath()
    {
        var folder = ResolveOutputFolder();

        // Reserve a collision-safe name now. A new file is created atomically, so a
        // repeated start in the same second gets PSR_..._001.mp4, _002.mp4, ...
        var baseName = $"PSR_{DateTime.Now:yyyyMMdd_HHmmss}";
        return UniquePath.Create(folder, baseName, ".mp4");
    }
}
