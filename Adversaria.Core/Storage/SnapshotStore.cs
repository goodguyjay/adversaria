using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Adversaria.Core.Storage;

/// <summary>A copy of a workspace file taken at the start of a session.</summary>
public sealed record SnapshotInfo(string Path, DateTime CreatedAtUtc);

/// <summary>
/// Keeps a short rotating history of per-session copies of a workspace file, stored outside the
/// workspace under an app-owned root, grouped by a hash of the workspace's path.
/// </summary>
public sealed class SnapshotStore
{
    public const int DefaultKeepCount = 5;
    private const string TimestampFormat = "yyyyMMdd'T'HHmmssfffffff";
    private const int TimestampLength = 22;
    private const string SnapshotExtension = ".snapshot";

    private readonly string _root;
    private readonly int _keepCount;
    private readonly TimeProvider _time;

    /// <summary>Creates a store rooted at <paramref name="root"/> that keeps the newest few snapshots.</summary>
    public SnapshotStore(string root, int keepCount = DefaultKeepCount, TimeProvider? time = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(keepCount, 1);
        _root = root;
        _keepCount = keepCount;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Lists the snapshots for a workspace, newest first.</summary>
    public IReadOnlyList<SnapshotInfo> List(string workspacePath)
    {
        var directory = DirectoryFor(workspacePath);
        if (!Directory.Exists(directory))
            return [];

        return Directory
            .EnumerateFiles(directory, "*" + SnapshotExtension)
            .Select(TryParse)
            .OfType<SnapshotInfo>()
            .OrderByDescending(s => System.IO.Path.GetFileName(s.Path), StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Copies the workspace file into a new snapshot and prunes the oldest ones beyond the keep
    /// count. Returns null when the workspace file does not exist yet.
    /// </summary>
    public SnapshotInfo? Take(string workspacePath)
    {
        if (!File.Exists(workspacePath))
            return null;

        var now = _time.GetUtcNow().UtcDateTime;
        var name =
            $"{now.ToString(TimestampFormat, CultureInfo.InvariantCulture)}-{Guid.NewGuid():N}"[
                ..40
            ] + SnapshotExtension;
        var path = System.IO.Path.Combine(DirectoryFor(workspacePath), name);

        AtomicFile.Write(
            path,
            destination =>
            {
                using var source = new FileStream(
                    workspacePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read
                );
                source.CopyTo(destination);
            }
        );

        var taken = new SnapshotInfo(path, now);
        Prune(workspacePath, taken);
        return taken;
    }

    /// <summary>Deletes a snapshot, doing nothing if it is already gone.</summary>
    public void Delete(SnapshotInfo snapshot) => File.Delete(snapshot.Path);

    /// <summary>Atomically replaces the workspace file with the contents of a snapshot.</summary>
    public void Restore(SnapshotInfo snapshot, string workspacePath) =>
        AtomicFile.Write(
            workspacePath,
            destination =>
            {
                using var source = File.OpenRead(snapshot.Path);
                source.CopyTo(destination);
            }
        );

    /// <summary>Deletes the oldest snapshots so at most the keep count remain, never <paramref name="keep"/>.</summary>
    private void Prune(string workspacePath, SnapshotInfo keep)
    {
        var surplus = List(workspacePath).Skip(_keepCount).Where(s => s.Path != keep.Path);
        foreach (var snapshot in surplus)
            Delete(snapshot);
    }

    /// <summary>Returns the folder holding every snapshot of one workspace path.</summary>
    private string DirectoryFor(string workspacePath)
    {
        var full = System.IO.Path.GetFullPath(workspacePath);
        if (OperatingSystem.IsWindows())
            full = full.ToUpperInvariant();

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(full)))[..16];
        return System.IO.Path.Combine(_root, hash);
    }

    /// <summary>Parses a snapshot file name into its info, or null for foreign files.</summary>
    private static SnapshotInfo? TryParse(string path)
    {
        var name = System.IO.Path.GetFileNameWithoutExtension(path);
        var timestamp = name.Length >= TimestampLength ? name[..TimestampLength] : "";
        return DateTime.TryParseExact(
            timestamp,
            TimestampFormat,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var created
        )
            ? new SnapshotInfo(path, created)
            : null;
    }
}
