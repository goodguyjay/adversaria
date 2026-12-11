namespace Adversaria.Core.Storage;

/// <summary>Crash-safe file replacement: write to a temp file beside the target, then move over it.</summary>
public static class AtomicFile
{
    /// <summary>
    /// Writes a file by streaming into a temp file in the same directory and then atomically
    /// moving it over <paramref name="path"/>. On any failure the real file is left untouched and
    /// the temp file is removed.
    /// </summary>
    public static void Write(string path, Action<Stream> write)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(directory);
        var tempPath = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");

        try
        {
            using (
                var stream = new FileStream(
                    tempPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None
                )
            )
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }

            File.Move(tempPath, path, overwrite: true);
        }
        catch
        {
            TryDelete(tempPath);
            throw;
        }
    }

    /// <summary>
    /// Deletes temp files left beside <paramref name="path"/> by a write that never finished,
    /// for example because the process was killed mid-save.
    /// </summary>
    public static void DeleteStaleTempFiles(string path)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        if (!Directory.Exists(directory))
            return;

        foreach (
            var stale in Directory.EnumerateFiles(directory, $".{Path.GetFileName(path)}.*.tmp")
        )
        {
            TryDelete(stale);
        }
    }

    /// <summary>Deletes a file, ignoring failures; used only for best-effort cleanup.</summary>
    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
