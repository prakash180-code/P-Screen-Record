namespace PScreenRecord.Infrastructure.Paths;

public static class AppPaths
{
    public static string InstallRoot
    {
        get
        {
            var root = Environment.GetEnvironmentVariable("PSR_INSTALL_ROOT");
            if (string.IsNullOrWhiteSpace(root)) root = @"E:\P-Screen Record";
            var drive = Path.GetPathRoot(root);
            if (string.IsNullOrEmpty(drive) || !drive.StartsWith("E:", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Application must be installed on E: drive. Got: {root}");
            return root;
        }
    }

    public static string Application => Path.Combine(InstallRoot, "Application");
    public static string Dependencies => Path.Combine(InstallRoot, "Dependencies");
    public static string Ffmpeg => Path.Combine(Dependencies, "FFmpeg");
    public static string Cache => Path.Combine(InstallRoot, "Cache");
    public static string VideoCache => Path.Combine(Cache, "VideoCache");
    public static string AudioCache => Path.Combine(Cache, "AudioCache");
    public static string ProcessingCache => Path.Combine(Cache, "ProcessingCache");
    public static string Temp => Path.Combine(InstallRoot, "Temp");
    public static string TempRecordingFiles => Path.Combine(Temp, "Temporary Recording Files");
    public static string Recordings => Path.Combine(InstallRoot, "Recordings");
    public static string Logs => Path.Combine(InstallRoot, "Logs");
    public static string Settings => Path.Combine(InstallRoot, "Settings");
    public static string Thumbnails => Path.Combine(InstallRoot, "Thumbnails");
    public static string Backups => Path.Combine(InstallRoot, "Backups");

    public static string RecordingYearFolder(int year) => Path.Combine(Recordings, year.ToString());
    public static string DefaultRecordingFile(int year) =>
        Path.Combine(RecordingYearFolder(year), $"PSR_{DateTime.Now:yyyyMMdd_HHmmss}.mp4");

    public static void EnsureCreated()
    {
        foreach (var p in new[] { Application, Ffmpeg, VideoCache, AudioCache, ProcessingCache, TempRecordingFiles, Recordings, Logs, Settings, Thumbnails, Backups })
            Directory.CreateDirectory(p);
        Directory.CreateDirectory(RecordingYearFolder(DateTime.Now.Year));
    }
}
