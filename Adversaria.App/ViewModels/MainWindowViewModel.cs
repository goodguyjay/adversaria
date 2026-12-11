using Adversaria.App.Services;
using Adversaria.Core;
using Adversaria.Core.Greetings;
using Adversaria.Core.Model;
using Adversaria.Core.Storage;
using Adversaria.Core.Updates;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Adversaria.App.ViewModels;

/// <summary>The sections shown in the sidebar navigation.</summary>
public enum AppSection
{
    Library,
    Graph,
    Themes,
}

/// <summary>A dismissible banner above the page, with an optional single action.</summary>
public sealed record ShellNotice(
    string Message,
    string? ActionLabel = null,
    Action? Action = null,
    string DismissLabel = "dismiss",
    Action? OnDismiss = null
);

/// <summary>
/// The application shell: owns the open workspace, the sidebar, navigation, the settings dialog,
/// the session greeting and the welcome (no workspace) state.
/// </summary>
public sealed partial class MainWindowViewModel : ViewModelBase, INavigator
{
    public const double MinSidebarWidth = 200;
    public const double MaxSidebarWidth = 480;
    private const double CollapsedSidebarWidth = 72;

    private readonly WorkspaceService _workspaces;
    private readonly IFileDialogService _dialogs;
    private readonly IThemeApplier _themes;
    private readonly CatalogServices _catalog;
    private readonly Random _random;
    private readonly Func<DateTime> _now;
    private PickedGreeting? _greeting;
    private LibraryViewModel? _library;
    private double _expandedSidebarWidth = 240;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoWorkspace))]
    public partial bool HasWorkspace { get; set; }

    [ObservableProperty]
    public partial ViewModelBase? CurrentPage { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLibrarySection))]
    [NotifyPropertyChangedFor(nameof(IsGraphSection))]
    [NotifyPropertyChangedFor(nameof(IsThemesSection))]
    public partial AppSection ActiveSection { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSidebarExpanded))]
    [NotifyPropertyChangedFor(nameof(SidebarWidth))]
    [NotifyPropertyChangedFor(nameof(SidebarPadding))]
    [NotifyPropertyChangedFor(nameof(SeamMargin))]
    [NotifyPropertyChangedFor(nameof(ResizeHandleMargin))]
    [NotifyPropertyChangedFor(nameof(CollapseToggleLabel))]
    [NotifyPropertyChangedFor(nameof(CollapseChevronAngle))]
    public partial bool IsSidebarCollapsed { get; set; }

    [ObservableProperty]
    public partial bool IsSettingsOpen { get; set; }

    [ObservableProperty]
    public partial string WelcomeMessage { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotice))]
    public partial ShellNotice? Notice { get; private set; }

    [ObservableProperty]
    public partial object? SidebarExtras { get; set; }

    [ObservableProperty]
    public partial string StorageText { get; private set; } = "";

    /// <summary>Creates the shell. The random source and clock are injectable for tests.</summary>
    public MainWindowViewModel(
        WorkspaceService workspaces,
        IFileDialogService dialogs,
        IThemeApplier themes,
        CatalogServices catalog,
        Random? random = null,
        Func<DateTime>? now = null,
        IUpdateService? updates = null
    )
    {
        _workspaces = workspaces;
        _dialogs = dialogs;
        _themes = themes;
        _catalog = catalog;
        _random = random ?? Random.Shared;
        _now = now ?? (() => DateTime.Now);
        Updates = new UpdatesViewModel(
            updates ?? new VelopackUpdateService(null),
            AppVersion.Current
        );
        _workspaces.WorkspaceChanged += (_, _) => OnWorkspaceChanged();
        _workspaces.Saved += (_, _) => UpdateStorage();
        _workspaces.SaveFailed += (_, ex) =>
            Notice = new ShellNotice($"couldn't save your changes: {ex.Message}");
    }

    /// <summary>Refreshes the workspace size shown in the sidebar footer.</summary>
    private void UpdateStorage() =>
        StorageText = _workspaces.FileSizeBytes is { } bytes ? FileSize.Format(bytes) : "";

    /// <summary>The settings dialog's update checker.</summary>
    public UpdatesViewModel Updates { get; }

    public bool HasNoWorkspace => !HasWorkspace;
    public bool HasNotice => Notice is not null;
    public bool IsSidebarExpanded => !IsSidebarCollapsed;
    public bool IsLibrarySection => ActiveSection == AppSection.Library;
    public bool IsGraphSection => ActiveSection == AppSection.Graph;
    public bool IsThemesSection => ActiveSection == AppSection.Themes;

    public double SidebarWidth =>
        IsSidebarCollapsed ? CollapsedSidebarWidth : _expandedSidebarWidth;

    public Thickness SidebarPadding =>
        IsSidebarCollapsed ? new Thickness(16, 24) : new Thickness(24, 32);

    /// <summary>Margin that places the collapse toggle straddling the sidebar's right edge.</summary>
    public Thickness SeamMargin => new(SidebarWidth - 14, 28, 0, 0);

    /// <summary>Margin that places the sidebar's drag handle on its right edge.</summary>
    public Thickness ResizeHandleMargin => new(SidebarWidth - 3, 0, 0, 0);

    public double CollapseChevronAngle => IsSidebarCollapsed ? 180 : 0;

    public string CollapseToggleLabel => IsSidebarCollapsed ? "expand sidebar" : "collapse sidebar";

    /// <summary>The persisted display name. Empty when the user has not set one.</summary>
    public string UserName
    {
        get => _workspaces.Current?.State.UserName ?? "";
        set
        {
            if (_workspaces.Current is not { } workspace || workspace.State.UserName == value)
                return;

            workspace.State.UserName = value;
            _workspaces.RequestSave();
            OnPropertyChanged();
            OnPropertyChanged(nameof(GreetingText));
            OnPropertyChanged(nameof(Initial));
        }
    }

    /// <summary>The greeting drawn once when the workspace was opened, rendered with the name.</summary>
    public string GreetingText => _greeting?.Render(UserName) ?? "";

    /// <summary>The optional personal Google Books API key (per machine, not in the workspace).</summary>
    public string GoogleBooksApiKey
    {
        get => _workspaces.GoogleBooksApiKey;
        set
        {
            _workspaces.GoogleBooksApiKey = value;
            OnPropertyChanged();
        }
    }

    /// <summary>The single letter shown in the collapsed sidebar.</summary>
    public string Initial =>
        string.IsNullOrWhiteSpace(UserName) ? "A" : UserName.Trim()[..1].ToUpperInvariant();

    /// <summary>The window state saved in the workspace, applied when it is opened.</summary>
    public WindowStateKind SavedWindowState =>
        _workspaces.Current?.State.WindowState ?? WindowStateKind.Normal;

    /// <summary>Opens the last used workspace if it still exists, otherwise shows the welcome page.</summary>
    public void Initialize()
    {
        if (_workspaces.LastWorkspacePath is { } last && File.Exists(last))
            TryOpen(last, create: false);
    }

    /// <summary>Records a window state change so it is restored next time.</summary>
    public void RememberWindowState(WindowStateKind state)
    {
        if (_workspaces.Current is not { } workspace || workspace.State.WindowState == state)
            return;

        workspace.State.WindowState = state;
        _workspaces.RequestSave();
    }

    /// <summary>Lets the user pick an existing workspace and opens it.</summary>
    [RelayCommand]
    private async Task OpenWorkspaceAsync()
    {
        if (await _dialogs.PickWorkspaceToOpenAsync() is { } path)
            TryOpen(path, create: false);
    }

    /// <summary>Lets the user choose a location and creates an empty workspace there.</summary>
    [RelayCommand]
    private async Task NewWorkspaceAsync()
    {
        if (await _dialogs.PickWorkspaceToCreateAsync() is { } path)
            TryOpen(path, create: true);
    }

    /// <summary>Collapses or expands the sidebar and remembers the choice.</summary>
    [RelayCommand]
    private void ToggleSidebar()
    {
        IsSidebarCollapsed = !IsSidebarCollapsed;
        if (_workspaces.Current is not { } workspace)
            return;
        workspace.State.SidebarCollapsed = IsSidebarCollapsed;
        _workspaces.RequestSave();
    }

    /// <summary>
    /// Resizes the expanded sidebar to a width (clamped to the allowed range) and remembers it. Does
    /// nothing while the sidebar is collapsed.
    /// </summary>
    public void SetSidebarWidth(double width)
    {
        if (IsSidebarCollapsed)
            return;

        _expandedSidebarWidth = Math.Clamp(width, MinSidebarWidth, MaxSidebarWidth);
        OnPropertyChanged(nameof(SidebarWidth));
        OnPropertyChanged(nameof(SeamMargin));
        OnPropertyChanged(nameof(ResizeHandleMargin));
        if (_workspaces.Current is not { } workspace)
            return;
        workspace.State.SidebarWidth = _expandedSidebarWidth;
        _workspaces.RequestSave();
    }

    /// <summary>
    /// Handles the Escape key anywhere in the window: closes the settings dialog, else lets the current
    /// page back out of whatever is open. Returns whether the key was used.
    /// </summary>
    public bool HandleEscape()
    {
        if (!IsSettingsOpen)
            return CurrentPage is BookDetailViewModel detail && detail.HandleEscape();
        IsSettingsOpen = false;
        return true;
    }

    /// <summary>Opens the settings dialog.</summary>
    [RelayCommand]
    private void OpenSettings() => IsSettingsOpen = true;

    /// <summary>Closes the settings dialog.</summary>
    [RelayCommand]
    private void CloseSettings() => IsSettingsOpen = false;

    /// <summary>Hides the current banner.</summary>
    [RelayCommand]
    private void DismissNotice()
    {
        var onDismiss = Notice?.OnDismiss;
        Notice = null;
        onDismiss?.Invoke();
    }

    /// <summary>Runs the banner's action and hides the banner.</summary>
    [RelayCommand]
    private void RunNoticeAction()
    {
        var action = Notice?.Action;
        Notice = null;
        action?.Invoke();
    }

    /// <summary>Shows the library grid.</summary>
    [RelayCommand]
    public void ShowLibrary()
    {
        if (_library is null)
            return;

        _library.Refresh();
        Show(AppSection.Library, _library, "library");
    }

    /// <summary>Shows the library section's graph page.</summary>
    [RelayCommand]
    private void ShowGraphSection() => ShowGraph();

    /// <summary>Shows the connections graph.</summary>
    public void ShowGraph(string? nodeId = null) =>
        Show(AppSection.Graph, new GraphViewModel(_workspaces, this, nodeId), "graph");

    /// <summary>Shows the themes page.</summary>
    [RelayCommand]
    public void ShowThemes() =>
        Show(AppSection.Themes, new ThemesViewModel(_workspaces, _themes), "themes");

    /// <summary>Shows one book's detail page.</summary>
    public void ShowBook(string bookId)
    {
        if (_library is null)
            return;

        if (_workspaces.Current?.Library.Books.All(b => b.Id != bookId) != false)
        {
            ShowLibrary();
            return;
        }

        Show(
            AppSection.Library,
            new BookDetailViewModel(_workspaces, this, _dialogs, _catalog, bookId),
            "library",
            remember: false
        );
    }

    /// <summary>Shows the add-book flow.</summary>
    public void ShowAddBook() =>
        Show(
            AppSection.Library,
            new AddBookViewModel(_workspaces, this, _dialogs, _catalog),
            "library",
            remember: false
        );

    /// <summary>Makes a page current and, for the three main sections, remembers it as the last view.</summary>
    private void Show(AppSection section, ViewModelBase page, string view, bool remember = true)
    {
        ActiveSection = section;
        CurrentPage = page;
        SidebarExtras = (page as ISidebarExtrasProvider)?.SidebarExtras;
        if (
            !remember
            || _workspaces.Current is not { } workspace
            || workspace.State.LastView == view
        )
            return;
        workspace.State.LastView = view;
        _workspaces.RequestSave();
    }

    /// <summary>Opens or creates a workspace, turning failures into a visible message.</summary>
    private void TryOpen(string path, bool create)
    {
        try
        {
            if (create)
                _workspaces.Create(path);
            else
                _workspaces.Open(path);
        }
        catch (Exception ex)
            when (ex is WorkspaceFormatException or IOException or UnauthorizedAccessException)
        {
            var message = $"couldn't open {Path.GetFileName(path)}: {ex.Message}";
            WelcomeMessage = message;
            if (HasWorkspace)
                Notice = new ShellNotice(message);
        }
    }

    /// <summary>Rebuilds all workspace-dependent state after a workspace opened or closed.</summary>
    private void OnWorkspaceChanged()
    {
        IsSettingsOpen = false;
        if (_workspaces.Current is not { } workspace)
        {
            HasWorkspace = false;
            CurrentPage = null;
            SidebarExtras = null;
            _library = null;
            return;
        }

        WelcomeMessage = "";
        Notice = null;
        _expandedSidebarWidth = Math.Clamp(
            workspace.State.SidebarWidth,
            MinSidebarWidth,
            MaxSidebarWidth
        );
        IsSidebarCollapsed = workspace.State.SidebarCollapsed;
        OnPropertyChanged(nameof(SidebarWidth));
        OnPropertyChanged(nameof(SeamMargin));
        OnPropertyChanged(nameof(ResizeHandleMargin));
        _themes.Apply(workspace.State.Theme, workspace.State.AccentColor);
        _greeting = GreetingPicker.Pick(GreetingPicker.BooksOf(workspace.Library), _now(), _random);
        _library = new LibraryViewModel(_workspaces, this);
        UpdateStorage();
        HasWorkspace = true;

        switch (workspace.State.LastView)
        {
            case "graph":
                ShowGraph();
                break;
            case "themes":
                ShowThemes();
                break;
            default:
                ShowLibrary();
                break;
        }

        OnPropertyChanged(nameof(UserName));
        OnPropertyChanged(nameof(GreetingText));
        OnPropertyChanged(nameof(Initial));
        OnPropertyChanged(nameof(SavedWindowState));
        OfferRecovery();
    }

    /// <summary>Offers to restore a backup when the previous session did not shut down cleanly.</summary>
    private void OfferRecovery()
    {
        if (_workspaces.Session?.LeftoverSnapshots.FirstOrDefault() is not { } snapshot)
            return;

        var when = snapshot.CreatedAtUtc.ToLocalTime().ToString("MMM d, HH:mm");
        Notice = new ShellNotice(
            $"adversaria didn't shut down cleanly last time. a backup from {when} exists; "
                + "restoring it replaces the current file.",
            "restore backup",
            () => _workspaces.RestoreSnapshot(snapshot),
            "discard backup",
            _workspaces.DiscardLeftoverSnapshots
        );
    }
}
