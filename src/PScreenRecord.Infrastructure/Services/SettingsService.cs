namespace PScreenRecord.Infrastructure.Services;

using PScreenRecord.Infrastructure.Paths;

using System.Text.Json;
using PScreenRecord.Core.Models;

public class AppSettings
{
    public string DefaultRecordingLocation { get; set; } = string.Empty;
    public int DefaultWidth { get; set; } = 1280;
    public int DefaultHeight { get; set; } = 720;
    public int DefaultFrameRate { get; set; } = 15;
    public VideoQuality DefaultQuality { get; set; } = VideoQuality.Normal;
    public int DefaultAudioBitrateKbps { get; set; } = 128;
    public string DefaultMicrophoneDeviceId { get; set; } = string.Empty;
    public bool SystemAudioEnabled { get; set; } = true;
    public bool StartMinimized { get; set; } = false;
    public bool FloatingControlAlwaysOnTop { get; set; } = true;
    public bool AutoOpenFolder { get; set; } = true;
    public bool AutoOpenFolderAfterStop { get; set; } = true;
}

public interface ISettingsService
{
    AppSettings Settings { get; }
    Task LoadAsync();
    Task SaveAsync();
}

public class SettingsService : ISettingsService
{
    private readonly string _settingsPath;
    private AppSettings _settings = new();

    public AppSettings Settings => _settings;

    public SettingsService()
    {
        AppPaths.EnsureCreated();
        var appFolder = AppPaths.Settings;
        Directory.CreateDirectory(appFolder);
        _settingsPath = Path.Combine(appFolder, "settings.json");
        _settings.DefaultRecordingLocation = NormalizeLocation(_settings.DefaultRecordingLocation);
    }

    public async Task LoadAsync()
    {
        if (!File.Exists(_settingsPath)) return;
        try
        {
            var json = await File.ReadAllTextAsync(_settingsPath);
            _settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            _settings.DefaultRecordingLocation = NormalizeLocation(_settings.DefaultRecordingLocation);
        }
        catch
        {
            _settings = new AppSettings();
            _settings.DefaultRecordingLocation = NormalizeLocation(_settings.DefaultRecordingLocation);
        }
    }

    public async Task SaveAsync()
    {
        try
        {
            _settings.DefaultRecordingLocation = NormalizeLocation(_settings.DefaultRecordingLocation);
            var json = JsonSerializer.Serialize(_settings, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(_settingsPath, json);
        }
        catch (Exception)
        {
            // settings write failure is non-fatal
        }
    }

    /// <summary>
    /// Keeps recordings on the install drive and defaults to the current year folder.
    /// A custom E: folder chosen by the user is preserved.
    /// </summary>
    private static string NormalizeLocation(string? path)
    {
        var currentYearFolder = AppPaths.RecordingYearFolder(DateTime.Now.Year);
        if (string.IsNullOrWhiteSpace(path)) return currentYearFolder;

        try
        {
            var full = Path.GetFullPath(path);
            var installRoot = Path.GetPathRoot(Path.GetFullPath(AppPaths.InstallRoot));
            if (!string.Equals(Path.GetPathRoot(full), installRoot, StringComparison.OrdinalIgnoreCase))
                return currentYearFolder;

            // Roll the automatic year folder over on January 1st.
            var recordingsRoot = Path.GetFullPath(AppPaths.Recordings);
            if (full.StartsWith(recordingsRoot, StringComparison.OrdinalIgnoreCase))
            {
                var leaf = Path.GetFileName(full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (leaf.Length == 4 && int.TryParse(leaf, out var year) && year != DateTime.Now.Year)
                    return currentYearFolder;
            }

            return full;
        }
        catch
        {
            return currentYearFolder;
        }
    }
}
