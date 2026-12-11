using Adversaria.App.Services;
using Adversaria.App.ViewModels;
using Adversaria.Core.Catalog;
using Adversaria.Core.Covers;
using Adversaria.Core.Storage;
using NSubstitute;

namespace Adversaria.App.Tests.Support;

/// <summary>A shell wired to a temp app root, a real workspace service and substituted dialogs/themes.</summary>
public sealed class AppHost : IDisposable
{
    private readonly string _root;

    /// <summary>Builds the host; the random seed and clock make the greeting deterministic.</summary>
    public AppHost(int seed = 1, DateTime? now = null, IThemeApplier? themes = null)
    {
        _root = Path.Combine(
            Path.GetTempPath(),
            "adversaria-app-tests",
            Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(_root);
        Workspaces = new WorkspaceService(AppRoot, debounce: TimeSpan.FromHours(1));
        Dialogs = Substitute.For<IFileDialogService>();
        Themes = themes ?? Substitute.For<IThemeApplier>();
        Search = Substitute.For<IBookSearch>();
        Covers = Substitute.For<ICoverFetcher>();
        Catalog = new CatalogServices(Search, Covers);
        Shell = new MainWindowViewModel(
            Workspaces,
            Dialogs,
            Themes,
            Catalog,
            new Random(seed),
            () => now ?? new DateTime(2026, 10, 23, 8, 0, 0)
        );
    }

    public string AppRoot => Path.Combine(_root, "appdata");
    public string WorkspaceDir => Path.Combine(_root, "workspaces");
    public WorkspaceService Workspaces { get; }
    public IFileDialogService Dialogs { get; }
    public IThemeApplier Themes { get; }
    public IBookSearch Search { get; }
    public ICoverFetcher Covers { get; }
    public CatalogServices Catalog { get; }
    public MainWindowViewModel Shell { get; }

    /// <summary>Returns a path for a workspace file inside the host's temp folder.</summary>
    public string PathFor(string name)
    {
        Directory.CreateDirectory(WorkspaceDir);
        return Path.Combine(WorkspaceDir, name);
    }

    /// <summary>Writes a workspace file with the given content to disk and returns its path.</summary>
    public string WriteWorkspace(string name, Action<Workspace>? fill = null)
    {
        var path = PathFor(name);
        var workspace = Workspace.CreateNew();
        fill?.Invoke(workspace);
        workspace.SaveTo(path);
        return path;
    }

    /// <summary>Opens a workspace file through the service, as the open-file picker would.</summary>
    public void Open(string path) => Workspaces.Open(path);

    /// <summary>Shuts the service down cleanly and deletes the temp folder.</summary>
    public void Dispose()
    {
        Workspaces.Dispose();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException) { }
    }
}
