using System.IO.Compression;
using System.Text.Json;
using Adversaria.Core.Model;

namespace Adversaria.Core.Storage;

/// <summary>
/// An open <c>.adversaria</c> workspace: manifest, library, UI state and covers. Mutate the
/// exposed objects freely and call <see cref="Save"/>; saving always goes through
/// <see cref="AtomicFile"/>. Not thread-safe.
/// </summary>
public sealed class Workspace
{
    private readonly TimeProvider _time;
    private readonly HashSet<string> _coverIds;
    private readonly Dictionary<string, byte[]> _coverCache = new();
    private string? _sourcePath;

    /// <summary>Initializes a workspace from already-parsed parts.</summary>
    private Workspace(
        string? sourcePath,
        Manifest manifest,
        Library library,
        WorkspaceState state,
        IEnumerable<string> coverIds,
        TimeProvider time
    )
    {
        _sourcePath = sourcePath;
        Manifest = manifest;
        Library = library;
        State = state;
        _coverIds = new HashSet<string>(coverIds, StringComparer.Ordinal);
        _time = time;
    }

    /// <summary>The file this workspace was last opened from or saved to; null if never saved.</summary>
    public string? Path => _sourcePath;

    public Manifest Manifest { get; }
    public Library Library { get; }
    public WorkspaceState State { get; }

    /// <summary>Ids of the books that currently have a cover.</summary>
    public IReadOnlyCollection<string> CoverIds => _coverIds;

    /// <summary>Creates an empty in-memory workspace that has not been written anywhere yet.</summary>
    public static Workspace CreateNew(TimeProvider? time = null)
    {
        time ??= TimeProvider.System;
        var now = time.GetUtcNow().UtcDateTime;
        var manifest = new Manifest { CreatedAt = now, ModifiedAt = now };
        return new Workspace(null, manifest, new Library(), new WorkspaceState(), [], time);
    }

    /// <summary>Creates an empty workspace and writes it to <paramref name="path"/>.</summary>
    public static Workspace Create(string path, TimeProvider? time = null)
    {
        var workspace = CreateNew(time);
        workspace.SaveTo(path);
        return workspace;
    }

    /// <summary>
    /// Opens an existing workspace. The manifest is checked first so a future format version is
    /// rejected before anything else is parsed; <c>state.json</c> problems fall back to defaults.
    /// </summary>
    public static Workspace Open(string path, TimeProvider? time = null)
    {
        AtomicFile.DeleteStaleTempFiles(path);
        var fullPath = System.IO.Path.GetFullPath(path);

        try
        {
            using var file = new FileStream(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read
            );
            using var zip = new ZipArchive(file, ZipArchiveMode.Read);

            var manifest = ReadRequired<Manifest>(zip, WorkspaceFormat.ManifestEntry);
            if (manifest.FormatVersion > WorkspaceFormat.CurrentFormatVersion)
            {
                throw new WorkspaceFormatException(
                    $"This file uses format version {manifest.FormatVersion}, but this version of "
                        + $"adversaria only understands up to {WorkspaceFormat.CurrentFormatVersion}."
                );
            }

            var library = ReadRequired<Library>(zip, WorkspaceFormat.LibraryEntry);
            var state = ReadStateOrDefault(zip);
            var coverIds = zip
                .Entries.Select(e => e.FullName)
                .Where(n =>
                    n.StartsWith(WorkspaceFormat.CoversPrefix, StringComparison.Ordinal)
                    && n.EndsWith(WorkspaceFormat.CoverExtension, StringComparison.Ordinal)
                )
                .Select(n =>
                    n[WorkspaceFormat.CoversPrefix.Length..^WorkspaceFormat.CoverExtension.Length]
                )
                .Where(id => id.Length > 0)
                .ToList();

            return new Workspace(
                fullPath,
                manifest,
                library,
                state,
                coverIds,
                time ?? TimeProvider.System
            );
        }
        catch (InvalidDataException ex)
        {
            throw new WorkspaceFormatException("The file is not a valid .adversaria archive.", ex);
        }
    }

    /// <summary>Returns whether the book has a cover.</summary>
    public bool HasCover(string bookId) => _coverIds.Contains(bookId);

    /// <summary>Returns the book's WebP cover bytes, or null when it has none.</summary>
    public byte[]? GetCover(string bookId)
    {
        if (!_coverIds.Contains(bookId))
            return null;
        if (_coverCache.TryGetValue(bookId, out var cached))
            return cached;
        if (_sourcePath is null || !File.Exists(_sourcePath))
            return null;

        using var file = OpenForRead(_sourcePath);
        using var zip = new ZipArchive(file, ZipArchiveMode.Read);
        var entry = zip.GetEntry(CoverEntryName(bookId));
        if (entry is null)
            return null;

        var bytes = ReadAll(entry);
        _coverCache[bookId] = bytes;
        return bytes;
    }

    /// <summary>Sets or replaces a book's cover; the bytes must already be a compressed WebP.</summary>
    public void SetCover(string bookId, byte[] webp)
    {
        ValidateCoverId(bookId);
        _coverIds.Add(bookId);
        _coverCache[bookId] = webp;
    }

    /// <summary>Removes a book's cover; returns whether one existed.</summary>
    public bool RemoveCover(string bookId)
    {
        _coverCache.Remove(bookId);
        return _coverIds.Remove(bookId);
    }

    /// <summary>
    /// Deletes a book together with its annotations and cover, and removes its author too when no
    /// other book refers to them. Returns whether the book existed.
    /// </summary>
    public bool RemoveBook(string bookId)
    {
        var book = Library.Books.FirstOrDefault(b => b.Id == bookId);
        if (book is null)
            return false;

        Library.Books.Remove(book);
        RemoveCover(bookId);
        if (Library.Books.All(b => b.AuthorId != book.AuthorId))
            Library.Authors.Remove(book.AuthorId);

        return true;
    }

    /// <summary>Saves to the file this workspace was opened from or last saved to.</summary>
    public void Save()
    {
        if (_sourcePath is null)
            throw new InvalidOperationException("This workspace has no file yet; use SaveTo.");

        SaveTo(_sourcePath);
    }

    /// <summary>
    /// Writes the whole workspace to <paramref name="path"/> atomically and makes that path the
    /// workspace's file. Unchanged covers are copied from the previous file without re-encoding.
    /// </summary>
    public void SaveTo(string path)
    {
        var fullPath = System.IO.Path.GetFullPath(path);
        Manifest.ModifiedAt = _time.GetUtcNow().UtcDateTime;
        AtomicFile.Write(fullPath, stream => WriteArchive(stream));
        _sourcePath = fullPath;
    }

    /// <summary>Writes every entry of the zip into the stream: JSON optimal, covers stored.</summary>
    private void WriteArchive(Stream stream)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
        WriteJson(zip, WorkspaceFormat.ManifestEntry, Manifest);
        WriteJson(zip, WorkspaceFormat.LibraryEntry, Library);
        WriteJson(zip, WorkspaceFormat.StateEntry, State);

        FileStream? sourceFile = null;
        ZipArchive? source = null;
        try
        {
            foreach (var id in _coverIds.Order(StringComparer.Ordinal))
            {
                var name = CoverEntryName(id);
                var entry = zip.CreateEntry(name, CompressionLevel.NoCompression);
                using var destination = entry.Open();

                if (_coverCache.TryGetValue(id, out var bytes))
                {
                    destination.Write(bytes);
                    continue;
                }

                if (source is null)
                {
                    if (_sourcePath is null || !File.Exists(_sourcePath))
                        throw new InvalidOperationException($"Cover '{id}' has no data.");

                    sourceFile = OpenForRead(_sourcePath);
                    source = new ZipArchive(sourceFile, ZipArchiveMode.Read);
                }

                var sourceEntry =
                    source.GetEntry(name)
                    ?? throw new InvalidOperationException(
                        $"Cover '{id}' is missing from the file."
                    );
                using var sourceStream = sourceEntry.Open();
                sourceStream.CopyTo(destination);
            }
        }
        finally
        {
            source?.Dispose();
            sourceFile?.Dispose();
        }
    }

    /// <summary>Opens a workspace file for shared reading so snapshots can copy it concurrently.</summary>
    private static FileStream OpenForRead(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.Read);

    /// <summary>Returns the zip entry name for a book's cover.</summary>
    private static string CoverEntryName(string bookId) =>
        WorkspaceFormat.CoversPrefix + bookId + WorkspaceFormat.CoverExtension;

    /// <summary>Rejects ids that could escape the <c>covers/</c> folder or break the entry name.</summary>
    private static void ValidateCoverId(string bookId)
    {
        if (
            string.IsNullOrEmpty(bookId)
            || !bookId.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')
        )
        {
            throw new ArgumentException($"Invalid book id '{bookId}'.", nameof(bookId));
        }
    }

    /// <summary>Serializes a value into a new optimally compressed JSON entry.</summary>
    private static void WriteJson<T>(ZipArchive zip, string name, T value)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var stream = entry.Open();
        stream.Write(WorkspaceJson.Serialize(value));
    }

    /// <summary>Reads a mandatory JSON entry, mapping every failure to a format exception.</summary>
    private static T ReadRequired<T>(ZipArchive zip, string name)
    {
        var entry =
            zip.GetEntry(name) ?? throw new WorkspaceFormatException($"The file has no {name}.");
        try
        {
            return WorkspaceJson.Deserialize<T>(ReadAll(entry));
        }
        catch (JsonException ex)
        {
            throw new WorkspaceFormatException($"{name} could not be parsed.", ex);
        }
    }

    /// <summary>Reads <c>state.json</c>, using defaults when it is missing or unreadable.</summary>
    private static WorkspaceState ReadStateOrDefault(ZipArchive zip)
    {
        var entry = zip.GetEntry(WorkspaceFormat.StateEntry);
        if (entry is null)
            return new WorkspaceState();

        try
        {
            return WorkspaceJson.Deserialize<WorkspaceState>(ReadAll(entry));
        }
        catch (JsonException)
        {
            return new WorkspaceState();
        }
    }

    /// <summary>Reads an entire zip entry into memory.</summary>
    private static byte[] ReadAll(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
