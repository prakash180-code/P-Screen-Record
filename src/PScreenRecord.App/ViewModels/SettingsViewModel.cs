namespace PScreenRecord.App.ViewModels;

using System.IO;
using System.Windows.Input;
using PScreenRecord.Core.Interfaces;
using PScreenRecord.Core.Models;
using PScreenRecord.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;

public class SettingsViewModel : ViewModelBase
{
    private readonly ISettingsService _settings;

    private string _defaultLocation = string.Empty;
    private int _defaultWidth = 1280;
    private int _defaultHeight = 720;
    private int _defaultFrameRate = 15;
    private string _defaultQuality = "Normal";
    private bool _systemAudioEnabled = true;
    private bool _startMinimized;
    private bool _floatingAlwaysOnTop = true;
    private bool _autoOpenFolder = true;
    private string _defaultMicDevice = string.Empty;

    public string DefaultLocation
    {
        get => _defaultLocation;
        set => SetProperty(ref _defaultLocation, value);
    }

    public int DefaultWidth
    {
        get => _defaultWidth;
        set => SetProperty(ref _defaultWidth, value);
    }

    public int DefaultHeight
    {
        get => _defaultHeight;
        set => SetProperty(ref _defaultHeight, value);
    }

    public int DefaultFrameRate
    {
        get => _defaultFrameRate;
        set => SetProperty(ref _defaultFrameRate, value);
    }

    public string DefaultQuality
    {
        get => _defaultQuality;
        set => SetProperty(ref _defaultQuality, value);
    }

    public bool SystemAudioEnabled
    {
        get => _systemAudioEnabled;
        set => SetProperty(ref _systemAudioEnabled, value);
    }

    public bool StartMinimized
    {
        get => _startMinimized;
        set => SetProperty(ref _startMinimized, value);
    }

    public bool FloatingAlwaysOnTop
    {
        get => _floatingAlwaysOnTop;
        set => SetProperty(ref _floatingAlwaysOnTop, value);
    }

    public bool AutoOpenFolder
    {
        get => _autoOpenFolder;
        set => SetProperty(ref _autoOpenFolder, value);
    }

    public string DefaultMicDevice
    {
        get => _defaultMicDevice;
        set => SetProperty(ref _defaultMicDevice, value);
    }

    public ICommand SaveCommand { get; }
    public ICommand BrowseLocationCommand { get; }

    public SettingsViewModel()
    {
        _settings = App.Services.GetRequiredService<ISettingsService>();
        SaveCommand = new RelayCommand(_ => Save());
        BrowseLocationCommand = new RelayCommand(_ => BrowseLocation());
        Load();
    }

    private void Load()
    {
        var s = _settings.Settings;
        DefaultLocation = s.DefaultRecordingLocation;
        DefaultWidth = s.DefaultWidth;
        DefaultHeight = s.DefaultHeight;
        DefaultFrameRate = s.DefaultFrameRate;
        DefaultQuality = s.DefaultQuality.ToString();
        SystemAudioEnabled = s.SystemAudioEnabled;
        StartMinimized = s.StartMinimized;
        FloatingAlwaysOnTop = s.FloatingControlAlwaysOnTop;
        AutoOpenFolder = s.AutoOpenFolder;
        DefaultMicDevice = s.DefaultMicrophoneDeviceId;
    }

    private async void Save()
    {
        var s = _settings.Settings;
        s.DefaultRecordingLocation = DefaultLocation;
        s.DefaultWidth = DefaultWidth;
        s.DefaultHeight = DefaultHeight;
        s.DefaultFrameRate = DefaultFrameRate;
        s.DefaultQuality = ParseQuality(DefaultQuality);
        s.SystemAudioEnabled = SystemAudioEnabled;
        s.StartMinimized = StartMinimized;
        s.FloatingControlAlwaysOnTop = FloatingAlwaysOnTop;
        s.AutoOpenFolder = AutoOpenFolder;
        s.DefaultMicrophoneDeviceId = DefaultMicDevice;
        await _settings.SaveAsync();
    }

    private void BrowseLocation()
    {
    }

    private static VideoQuality ParseQuality(string q) => q switch
    {
        "Low" => VideoQuality.Low,
        "High" => VideoQuality.High,
        _ => VideoQuality.Normal
    };
}
