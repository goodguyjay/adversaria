using Adversaria.Core.Model;
using Adversaria.Core.Storage;
using Adversaria.Core.Tests.Support;

namespace Adversaria.Core.Tests.Storage;

public sealed class SnapshotTests
{
    /// <summary>Creates a store under the test directory with a shared manual clock.</summary>
    private static SnapshotStore NewStore(
        TestDirectory dir,
        ManualTimeProvider clock,
        int keep = 5
    ) => new(dir.File("snapshots"), keep, clock);

    /// <summary>The snapshot holds the file as it was at open, untouched by later saves.</summary>
    [Fact]
    public void Open_TakesSnapshotThatSurvivesLaterSaves()
    {
        using var dir = new TestDirectory();
        var clock = new ManualTimeProvider();
        var store = NewStore(dir, clock);
        var path = dir.File("lib.adversaria");
        Samples.FullWorkspace().SaveTo(path);
        var bytesAtOpen = File.ReadAllBytes(path);

        using var session = WorkspaceSession.Open(path, store, clock);
        session.Workspace.Library.Books.Clear();
        session.Workspace.Save();

        var snapshot = Assert.Single(store.List(path));
        Assert.Equal(bytesAtOpen, File.ReadAllBytes(snapshot.Path));
        Assert.NotEqual(bytesAtOpen, File.ReadAllBytes(path));
    }

    /// <summary>A clean shutdown removes this session's snapshot, so the next open sees none.</summary>
    [Fact]
    public void CleanShutdown_LeavesNothingForTheNextOpen()
    {
        using var dir = new TestDirectory();
        var clock = new ManualTimeProvider();
        var store = NewStore(dir, clock);
        var path = dir.File("lib.adversaria");
        Samples.FullWorkspace().SaveTo(path);

        WorkspaceSession.Open(path, store, clock).Dispose();
        clock.Advance(TimeSpan.FromMinutes(1));
        using var next = WorkspaceSession.Open(path, store, clock);

        Assert.Empty(next.LeftoverSnapshots);
        Assert.Single(store.List(path));
    }

    /// <summary>Disposing twice does not fail or delete anything else.</summary>
    [Fact]
    public void Dispose_IsIdempotent()
    {
        using var dir = new TestDirectory();
        var clock = new ManualTimeProvider();
        var store = NewStore(dir, clock);
        var path = dir.File("lib.adversaria");
        Samples.FullWorkspace().SaveTo(path);
        var session = WorkspaceSession.Open(path, store, clock);

        session.Dispose();
        session.Dispose();

        Assert.Empty(store.List(path));
    }

    /// <summary>A session that never disposed shows up as a leftover snapshot and can be restored.</summary>
    [Fact]
    public void UncleanShutdown_SurfacesSnapshotAndRestoreRecoversTheOldFile()
    {
        using var dir = new TestDirectory();
        var clock = new ManualTimeProvider();
        var store = NewStore(dir, clock);
        var path = dir.File("lib.adversaria");
        Samples.FullWorkspace().SaveTo(path);
        var goodBytes = File.ReadAllBytes(path);

        var crashed = WorkspaceSession.Open(path, store, clock);
        crashed.Workspace.Library.Books.Clear();
        crashed.Workspace.Save();
        // The crashed session is intentionally never disposed.

        clock.Advance(TimeSpan.FromMinutes(5));
        using var recovered = WorkspaceSession.Open(path, store, clock);

        var leftover = Assert.Single(recovered.LeftoverSnapshots);
        Assert.Empty(recovered.Workspace.Library.Books);
        store.Restore(leftover, path);
        Assert.Equal(goodBytes, File.ReadAllBytes(path));
        Assert.Equal(2, Workspace.Open(path).Library.Books.Count);
    }

    /// <summary>Only a clean shutdown of the current session deletes; older leftovers stay.</summary>
    [Fact]
    public void CleanShutdown_DeletesOnlyTheCurrentSessionsSnapshot()
    {
        using var dir = new TestDirectory();
        var clock = new ManualTimeProvider();
        var store = NewStore(dir, clock);
        var path = dir.File("lib.adversaria");
        Samples.FullWorkspace().SaveTo(path);
        _ = WorkspaceSession.Open(path, store, clock); // unclean
        var uncleanSnapshot = Assert.Single(store.List(path));

        clock.Advance(TimeSpan.FromMinutes(1));
        WorkspaceSession.Open(path, store, clock).Dispose();

        Assert.Equal([uncleanSnapshot], store.List(path));
    }

    /// <summary>Only the newest few snapshots are kept, and the newest is never pruned.</summary>
    [Fact]
    public void Rotation_KeepsTheNewestSnapshotsOnly()
    {
        using var dir = new TestDirectory();
        var clock = new ManualTimeProvider();
        var store = NewStore(dir, clock, keep: 3);
        var path = dir.File("lib.adversaria");
        Samples.FullWorkspace().SaveTo(path);

        var taken = new List<SnapshotInfo>();
        for (var i = 0; i < 6; i++)
        {
            clock.Advance(TimeSpan.FromMinutes(1));
            taken.Add(store.Take(path)!);
        }

        var remaining = store.List(path);
        Assert.Equal(3, remaining.Count);
        Assert.Equal(
            taken.AsEnumerable().Reverse().Take(3).Select(s => s.Path),
            remaining.Select(s => s.Path)
        );
    }

    /// <summary>Snapshots of different workspace files never mix.</summary>
    [Fact]
    public void Snapshots_AreKeptPerWorkspacePath()
    {
        using var dir = new TestDirectory();
        var clock = new ManualTimeProvider();
        var store = NewStore(dir, clock);
        var a = dir.File("a.adversaria");
        var b = dir.File("b.adversaria");
        Samples.FullWorkspace().SaveTo(a);
        Samples.FullWorkspace().SaveTo(b);

        store.Take(a);

        Assert.Single(store.List(a));
        Assert.Empty(store.List(b));
    }

    /// <summary>Taking a snapshot of a file that does not exist yet is a no-op.</summary>
    [Fact]
    public void Take_MissingFile_ReturnsNull()
    {
        using var dir = new TestDirectory();
        var store = NewStore(dir, new ManualTimeProvider());

        Assert.Null(store.Take(dir.File("nope.adversaria")));
    }

    /// <summary>Creating a brand new workspace through a session takes no snapshot.</summary>
    [Fact]
    public void Create_TakesNoSnapshot()
    {
        using var dir = new TestDirectory();
        var clock = new ManualTimeProvider();
        var store = NewStore(dir, clock);
        var path = dir.File("new.adversaria");

        using var session = WorkspaceSession.Create(path, store, clock);

        Assert.Empty(store.List(path));
        Assert.True(File.Exists(path));
        Assert.Empty(session.Workspace.Library.Books);
    }

    /// <summary>Foreign files in the snapshot folder are ignored.</summary>
    [Fact]
    public void List_IgnoresForeignFiles()
    {
        using var dir = new TestDirectory();
        var clock = new ManualTimeProvider();
        var store = NewStore(dir, clock);
        var path = dir.File("lib.adversaria");
        Samples.FullWorkspace().SaveTo(path);
        var snapshot = store.Take(path)!;
        File.WriteAllText(
            Path.Combine(Path.GetDirectoryName(snapshot.Path)!, "notes.snapshot"),
            "x"
        );

        Assert.Single(store.List(path));
    }
}
