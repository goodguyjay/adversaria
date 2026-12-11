using Adversaria.Core.Storage;

namespace Adversaria.App.Services;

/// <summary>
/// Owns the one open workspace session: opening, creating, closing, remembering the last file
/// and debounced autosave. Every edit calls <see cref="RequestSave"/>; there is no save button.
/// </summary>
public sealed class WorkspaceService : IDisposable
{
    private readonly AppConfigStore _config;
    private readonly SnapshotStore _snapshots;
    private readonly TimeSpan _debounce;
    private readonly SynchronizationContext? _uiContext;
    private readonly Lock _gate = new();
    private Timer? _timer;
    private bool _dirty;

    /// <summary>
    /// Creates the service. <paramref name="appRoot"/> holds config and snapshots. To debounce
    /// is how long after the last edit the file is written.
    /// </summary>
    public WorkspaceService(string appRoot, TimeSpan? debounce = null)
    {
        _config = new AppConfigStore(appRoot);
        _snapshots = new SnapshotStore(AppPaths.SnapshotsRoot(appRoot));
        _debounce = debounce ?? TimeSpan.FromMilliseconds(400);
        _uiContext = SynchronizationContext.Current;
    }

    public WorkspaceSession? Session { get; private set; }

    public Workspace? Current => Session?.Workspace;

    /// <summary>Raised after a workspace was opened, created or closed.</summary>
    public event EventHandler? WorkspaceChanged;

    /// <summary>Raised after every successful write of the workspace file.</summary>
    public event EventHandler? Saved;

    /// <summary>Raised when an autosave fails; the workspace stays dirty and is retried.</summary>
    public event EventHandler<Exception>? SaveFailed;

    /// <summary>The path of the workspace the app should reopen at start-up, if any.</summary>
    public string? LastWorkspacePath => _config.Load().LastWorkspacePath;

    /// <summary>The optional personal Google Books API key kept in the per-machine config.</summary>
    public string GoogleBooksApiKey
    {
        get => field ??= _config.Load().GoogleBooksApiKey ?? "";
        set
        {
            var trimmed = value.Trim();
            if (trimmed == GoogleBooksApiKey)
                return;

            field = trimmed;
            var config = _config.Load();
            config.GoogleBooksApiKey = trimmed.Length == 0 ? null : trimmed;
            _config.Save(config);
        }
    }

    /// <summary>The size in bytes of the open workspace file, or null when none is open.</summary>
    public long? FileSizeBytes =>
        Session?.Workspace.Path is { } path && File.Exists(path) ? new FileInfo(path).Length : null;

    /// <summary>Opens an existing workspace file, replacing any open one only if opening succeeds.</summary>
    public void Open(string path) => Switch(() => WorkspaceSession.Open(path, _snapshots), path);

    /// <summary>Creates a new empty workspace file, replacing any open one only on success.</summary>
    public void Create(string path) =>
        Switch(() => WorkspaceSession.Create(path, _snapshots), path);

    /// <summary>Flushes pending edits and shuts the current session down cleanly.</summary>
    public void Close()
    {
        if (Session is null)
            return;

        Flush();
        Session.Dispose();
        Session = null;
        WorkspaceChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Marks the workspace dirty and schedules a write after the debounce interval.</summary>
    public void RequestSave()
    {
        lock (_gate)
        {
            if (Session is null)
                return;

            _dirty = true;
            _timer ??= new Timer(_ => OnTimer(), null, Timeout.Infinite, Timeout.Infinite);
            _timer.Change(_debounce, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>Writes the workspace now if it has unsaved edits.</summary>
    public void Flush()
    {
        lock (_gate)
        {
            if (!_dirty || Session is null)
                return;

            try
            {
                Session.Workspace.Save();
                _dirty = false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                SaveFailed?.Invoke(this, ex);
                return;
            }
        }

        Saved?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Replaces the open workspace file with a snapshot and reopens it; every leftover snapshot of
    /// the earlier unclean sessions is consumed by this decision.
    /// </summary>
    public void RestoreSnapshot(SnapshotInfo snapshot)
    {
        var session = Session ?? throw new InvalidOperationException("No workspace is open.");
        var path = session.Workspace.Path!;
        var leftovers = session.LeftoverSnapshots;
        Close();
        _snapshots.Restore(snapshot, path);
        foreach (var leftover in leftovers)
            _snapshots.Delete(leftover);
        Open(path);
    }

    /// <summary>Deletes the backups left by earlier unclean sessions after the user declined them.</summary>
    public void DiscardLeftoverSnapshots()
    {
        if (Session is null)
            return;

        foreach (var leftover in Session.LeftoverSnapshots)
            _snapshots.Delete(leftover);
    }

    /// <summary>Stops the timer and shuts down cleanly.</summary>
    public void Dispose()
    {
        Close();
        _timer?.Dispose();
    }

    /// <summary>Opens the replacement session first so a failure leaves the old one untouched.</summary>
    private void Switch(Func<WorkspaceSession> openNext, string path)
    {
        var next = openNext();
        Close();
        Session = next;
        lock (_gate)
            _dirty = false;
        var config = _config.Load();
        config.LastWorkspacePath = Path.GetFullPath(path);
        _config.Save(config);
        WorkspaceChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Runs the debounced flush on the UI thread when there is one.</summary>
    private void OnTimer()
    {
        if (_uiContext is null)
            Flush();
        else
            _uiContext.Post(_ => Flush(), null);
    }
}
