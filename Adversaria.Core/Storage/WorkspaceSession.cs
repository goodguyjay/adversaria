namespace Adversaria.Core.Storage;

/// <summary>
/// One run of the app against one workspace file. Opening takes a snapshot before any edit;
/// <see cref="Dispose"/> (a clean shutdown) deletes only this session's snapshot, so any snapshot
/// still present at the next open means a previous session ended uncleanly.
/// </summary>
public sealed class WorkspaceSession : IDisposable
{
    private readonly SnapshotStore _snapshots;
    private readonly SnapshotInfo? _ownSnapshot;
    private bool _disposed;

    /// <summary>Wires a session around an already opened workspace.</summary>
    private WorkspaceSession(
        Workspace workspace,
        SnapshotStore snapshots,
        SnapshotInfo? ownSnapshot,
        IReadOnlyList<SnapshotInfo> leftoverSnapshots
    )
    {
        Workspace = workspace;
        _snapshots = snapshots;
        _ownSnapshot = ownSnapshot;
        LeftoverSnapshots = leftoverSnapshots;
    }

    public Workspace Workspace { get; }

    /// <summary>
    /// Snapshots from earlier sessions that never shut down cleanly, newest first. Empty when
    /// the last session ended normally.
    /// </summary>
    public IReadOnlyList<SnapshotInfo> LeftoverSnapshots { get; }

    /// <summary>Opens an existing workspace file and snapshots it before any edit can happen.</summary>
    public static WorkspaceSession Open(
        string path,
        SnapshotStore snapshots,
        TimeProvider? time = null
    )
    {
        var leftover = snapshots.List(path);
        var workspace = Workspace.Open(path, time);
        var own = snapshots.Take(path);
        return new WorkspaceSession(workspace, snapshots, own, leftover);
    }

    /// <summary>Creates a new workspace file; there is nothing to snapshot yet.</summary>
    public static WorkspaceSession Create(
        string path,
        SnapshotStore snapshots,
        TimeProvider? time = null
    )
    {
        var leftover = snapshots.List(path);
        var workspace = Workspace.Create(path, time);
        return new WorkspaceSession(workspace, snapshots, null, leftover);
    }

    /// <summary>Marks a clean shutdown by deleting this session's own snapshot.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (_ownSnapshot is not null)
            _snapshots.Delete(_ownSnapshot);
    }
}
