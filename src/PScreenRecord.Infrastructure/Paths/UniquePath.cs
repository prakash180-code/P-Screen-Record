namespace PScreenRecord.Infrastructure.Paths;

/// <summary>
/// Collision-safe file name allocation. Uses FileMode.CreateNew so two processes (or
/// two rapid recording starts) can never be handed the same path.
/// </summary>
public static class UniquePath
{
    /// <summary>
    /// Reserves a new, empty file inside <paramref name="directory"/> and returns its path.
    /// The first attempt uses <paramref name="baseName"/>; collisions append _001, _002, ...
    /// </summary>
    public static string Create(string directory, string baseName, string extension)
    {
        Directory.CreateDirectory(directory);
        if (!extension.StartsWith('.')) extension = "." + extension;

        for (int i = 0; i < 100000; i++)
        {
            var name = i == 0 ? baseName + extension : $"{baseName}_{i:000}{extension}";
            var path = Path.Combine(directory, name);
            try
            {
                // CreateNew is atomic: throws if the file appeared between attempts.
                using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                return path;
            }
            catch (IOException) when (File.Exists(path))
            {
                // Name taken, try the next suffix.
            }
        }

        throw new IOException($"Could not allocate a unique file name in '{directory}'.");
    }
}
