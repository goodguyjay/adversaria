using Adversaria.App.Services;
using Adversaria.Core.Model;
using Adversaria.Core.Storage;

namespace Adversaria.App.Tests;

public sealed class WorkspaceServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "adversaria-service-tests",
        Guid.NewGuid().ToString("N")
    );

    /// <summary>Deletes the temp folder.</summary>
    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException) { }
    }

    /// <summary>Returns a path inside the temp folder.</summary>
    private string PathFor(string name) => Path.Combine(_root, "files", name);

    /// <summary>Creating a workspace opens it, remembers the path and raises the change event.</summary>
    [Fact]
    public void Create_OpensRemembersAndRaisesEvent()
    {
        using var service = new WorkspaceService(_root, TimeSpan.FromHours(1));
        var raised = 0;
        service.WorkspaceChanged += (_, _) => raised++;

        service.Create(PathFor("a.adversaria"));

        Assert.NotNull(service.Current);
        Assert.Equal(1, raised);
        Assert.Equal(Path.GetFullPath(PathFor("a.adversaria")), service.LastWorkspacePath);
        Assert.True(service.FileSizeBytes > 0);
    }

    /// <summary>Flush writes pending edits and raises Saved; without edits it does nothing.</summary>
    [Fact]
    public void Flush_WritesOnlyWhenDirty()
    {
        using var service = new WorkspaceService(_root, TimeSpan.FromHours(1));
        var path = PathFor("a.adversaria");
        service.Create(path);
        var saved = 0;
        service.Saved += (_, _) => saved++;

        service.Flush();
        Assert.Equal(0, saved);

        service.Current!.Library.Books.Add(new Book { Id = "b_1", Title = "T" });
        service.RequestSave();
        service.Flush();

        Assert.Equal(1, saved);
        Assert.Single(Workspace.Open(path).Library.Books);
    }

    /// <summary>The debounce timer eventually saves on its own.</summary>
    [Fact]
    public void RequestSave_SavesAfterTheDebounce()
    {
        using var service = new WorkspaceService(_root, TimeSpan.FromMilliseconds(30));
        var path = PathFor("a.adversaria");
        service.Create(path);
        service.Current!.Library.Books.Add(new Book { Id = "b_1", Title = "T" });

        service.RequestSave();
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline && Workspace.Open(path).Library.Books.Count == 0)
            Thread.Sleep(20);

        Assert.Single(Workspace.Open(path).Library.Books);
    }

    /// <summary>Closing flushes pending edits and counts as a clean shutdown.</summary>
    [Fact]
    public void Close_FlushesAndDeletesTheSessionSnapshot()
    {
        var path = PathFor("a.adversaria");
        using (var first = new WorkspaceService(_root, TimeSpan.FromHours(1)))
            first.Create(path);

        var service = new WorkspaceService(_root, TimeSpan.FromHours(1));
        service.Open(path);
        service.Current!.Library.Books.Add(new Book { Id = "b_1", Title = "T" });
        service.RequestSave();
        service.Close();

        Assert.Single(Workspace.Open(path).Library.Books);
        var store = new SnapshotStore(AppPaths.SnapshotsRoot(_root));
        Assert.Empty(store.List(path));
        service.Dispose();
    }

    /// <summary>A failing open leaves the already open workspace untouched.</summary>
    [Fact]
    public void Open_Failure_KeepsTheCurrentSession()
    {
        using var service = new WorkspaceService(_root, TimeSpan.FromHours(1));
        service.Create(PathFor("good.adversaria"));
        var bad = PathFor("bad.adversaria");
        File.WriteAllText(bad, "nope");

        Assert.Throws<WorkspaceFormatException>(() => service.Open(bad));

        Assert.EndsWith("good.adversaria", service.Current!.Path);
    }

    /// <summary>A save failure is reported and the workspace stays dirty for a retry.</summary>
    [Fact]
    public void Flush_SaveFailure_RaisesEventAndRetriesLater()
    {
        using var service = new WorkspaceService(_root, TimeSpan.FromHours(1));
        var path = PathFor("a.adversaria");
        service.Create(path);
        Exception? failure = null;
        service.SaveFailed += (_, ex) => failure = ex;
        service.Current!.Library.Books.Add(new Book { Id = "b_1", Title = "T" });
        service.RequestSave();

        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            service.Flush();
        Assert.NotNull(failure);

        service.Flush();
        Assert.Single(Workspace.Open(path).Library.Books);
    }
}
