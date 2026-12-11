using Adversaria.App.Services;
using Adversaria.App.Tests.Support;
using Adversaria.App.ViewModels;
using Adversaria.Core.Model;
using Adversaria.Core.Storage;
using Avalonia.Headless.XUnit;
using NSubstitute;

namespace Adversaria.App.Tests;

public sealed class ShellViewModelTests
{
    /// <summary>With no remembered workspace the shell shows the welcome state.</summary>
    [Fact]
    public void Initialize_WithoutLastWorkspace_ShowsWelcome()
    {
        using var host = new AppHost();

        host.Shell.Initialize();

        Assert.False(host.Shell.HasWorkspace);
        Assert.True(host.Shell.HasNoWorkspace);
        Assert.Null(host.Shell.CurrentPage);
    }

    /// <summary>Creating a workspace through the picker writes the file and opens the library.</summary>
    [Fact]
    public async Task NewWorkspace_CreatesFileAndShowsLibrary()
    {
        using var host = new AppHost();
        var path = host.PathFor("mine.adversaria");
        host.Dialogs.PickWorkspaceToCreateAsync().Returns(Task.FromResult<string?>(path));

        await host.Shell.NewWorkspaceCommand.ExecuteAsync(null);

        Assert.True(File.Exists(path));
        Assert.True(host.Shell.HasWorkspace);
        Assert.IsType<LibraryViewModel>(host.Shell.CurrentPage);
        Assert.Equal(AppSection.Library, host.Shell.ActiveSection);
        host.Themes.Received().Apply("modern-dark", "#cf8a5f");
    }

    /// <summary>A canceled picker changes nothing.</summary>
    [Fact]
    public async Task CancelledPickers_ChangeNothing()
    {
        using var host = new AppHost();
        host.Dialogs.PickWorkspaceToCreateAsync().Returns(Task.FromResult<string?>(null));
        host.Dialogs.PickWorkspaceToOpenAsync().Returns(Task.FromResult<string?>(null));

        await host.Shell.NewWorkspaceCommand.ExecuteAsync(null);
        await host.Shell.OpenWorkspaceCommand.ExecuteAsync(null);

        Assert.False(host.Shell.HasWorkspace);
        Assert.Equal("", host.Shell.WelcomeMessage);
    }

    /// <summary>Opening an existing workspace through the picker shows its data.</summary>
    [Fact]
    public async Task OpenWorkspace_LoadsExistingFile()
    {
        using var host = new AppHost();
        var path = host.WriteWorkspace("old.adversaria", w => w.State.UserName = "Jay");
        host.Dialogs.PickWorkspaceToOpenAsync().Returns(Task.FromResult<string?>(path));

        await host.Shell.OpenWorkspaceCommand.ExecuteAsync(null);

        Assert.True(host.Shell.HasWorkspace);
        Assert.Equal("Jay", host.Shell.UserName);
        Assert.Equal("J", host.Shell.Initial);
    }

    /// <summary>A file that is not a workspace produces a message instead of a crash.</summary>
    [Fact]
    public async Task OpenWorkspace_InvalidFile_ShowsMessageOnWelcome()
    {
        using var host = new AppHost();
        var path = host.PathFor("bad.adversaria");
        File.WriteAllText(path, "not a zip");
        host.Dialogs.PickWorkspaceToOpenAsync().Returns(Task.FromResult<string?>(path));

        await host.Shell.OpenWorkspaceCommand.ExecuteAsync(null);

        Assert.False(host.Shell.HasWorkspace);
        Assert.Contains("bad.adversaria", host.Shell.WelcomeMessage);
    }

    /// <summary>A failed open while a workspace is open leaves it open and shows a banner.</summary>
    [Fact]
    public async Task OpenWorkspace_FailureKeepsCurrentWorkspace()
    {
        using var host = new AppHost();
        host.Open(host.WriteWorkspace("good.adversaria"));
        var bad = host.PathFor("bad.adversaria");
        File.WriteAllText(bad, "nope");
        host.Dialogs.PickWorkspaceToOpenAsync().Returns(Task.FromResult<string?>(bad));

        await host.Shell.OpenWorkspaceCommand.ExecuteAsync(null);

        Assert.True(host.Shell.HasWorkspace);
        Assert.True(host.Shell.HasNotice);
        Assert.EndsWith("good.adversaria", host.Workspaces.Current!.Path);
    }

    /// <summary>The next start reopens the last workspace automatically.</summary>
    [Fact]
    public void Initialize_ReopensLastWorkspace()
    {
        using var host = new AppHost();
        host.Open(host.WriteWorkspace("last.adversaria"));
        host.Workspaces.Close();
        Assert.False(host.Shell.HasWorkspace);

        host.Shell.Initialize();

        Assert.True(host.Shell.HasWorkspace);
    }

    /// <summary>A remembered file that has been deleted falls back to the welcome page.</summary>
    [Fact]
    public void Initialize_MissingLastWorkspace_ShowsWelcome()
    {
        using var host = new AppHost();
        var path = host.WriteWorkspace("gone.adversaria");
        host.Open(path);
        host.Workspaces.Close();
        File.Delete(path);

        host.Shell.Initialize();

        Assert.False(host.Shell.HasWorkspace);
    }

    /// <summary>The greeting follows the saved name live and persists the name after a flush.</summary>
    [Fact]
    public void UserName_UpdatesGreetingAndPersists()
    {
        using var host = new AppHost(seed: 5);
        var path = host.WriteWorkspace("a.adversaria");
        host.Open(path);
        var before = host.Shell.GreetingText;

        host.Shell.UserName = "Jay";
        host.Workspaces.Flush();

        Assert.NotEmpty(before);
        Assert.DoesNotContain("Jay", before);
        Assert.Equal("Jay", Workspace.Open(path).State.UserName);
        Assert.Equal("J", host.Shell.Initial);
    }

    /// <summary>Toggling the sidebar changes its width and is persisted.</summary>
    [Fact]
    public void ToggleSidebar_ChangesWidthAndPersists()
    {
        using var host = new AppHost();
        var path = host.WriteWorkspace("a.adversaria");
        host.Open(path);
        Assert.Equal(240, host.Shell.SidebarWidth);

        host.Shell.ToggleSidebarCommand.Execute(null);
        host.Workspaces.Flush();

        Assert.Equal(72, host.Shell.SidebarWidth);
        Assert.False(host.Shell.IsSidebarExpanded);
        Assert.True(Workspace.Open(path).State.SidebarCollapsed);
    }

    /// <summary>A collapsed sidebar and last view saved in the file are restored on open.</summary>
    [AvaloniaFact]
    public void Open_RestoresCollapsedSidebarAndLastView()
    {
        using var host = new AppHost();
        var path = host.WriteWorkspace(
            "a.adversaria",
            w =>
            {
                w.State.SidebarCollapsed = true;
                w.State.LastView = "themes";
            }
        );

        host.Open(path);

        Assert.True(host.Shell.IsSidebarCollapsed);
        Assert.Equal(AppSection.Themes, host.Shell.ActiveSection);
        Assert.IsType<ThemesViewModel>(host.Shell.CurrentPage);
    }

    /// <summary>Navigating between sections remembers the last view in the workspace.</summary>
    [Fact]
    public void Navigation_RemembersLastView()
    {
        using var host = new AppHost();
        var path = host.WriteWorkspace("a.adversaria");
        host.Open(path);

        host.Shell.ShowGraphSectionCommand.Execute(null);
        host.Workspaces.Flush();

        Assert.True(host.Shell.IsGraphSection);
        Assert.IsType<GraphViewModel>(host.Shell.CurrentPage);
        Assert.Equal("graph", Workspace.Open(path).State.LastView);
    }

    /// <summary>Window state changes are persisted, and the saved value is exposed on open.</summary>
    [Fact]
    public void WindowState_IsRememberedAndRestored()
    {
        using var host = new AppHost();
        var path = host.WriteWorkspace("a.adversaria");
        host.Open(path);

        host.Shell.RememberWindowState(WindowStateKind.Maximized);
        host.Workspaces.Flush();
        host.Workspaces.Close();
        host.Open(path);

        Assert.Equal(WindowStateKind.Maximized, host.Shell.SavedWindowState);
    }

    /// <summary>The shell exposes the workspace file size for the sidebar footer, whatever page is open.</summary>
    [Fact]
    public void Storage_ShowsTheFileSizeOnEveryPage()
    {
        using var host = new AppHost();
        host.Open(host.WriteWorkspace("a.adversaria", w => SampleLibrary.Fill(w)));

        Assert.Matches(@"^\d+(\.\d)? (B|KB|MB)$", host.Shell.StorageText);

        host.Shell.ShowGraphSectionCommand.Execute(null);

        Assert.Matches(@"^\d+(\.\d)? (B|KB|MB)$", host.Shell.StorageText);
    }

    /// <summary>The settings dialog opens and closes.</summary>
    [Fact]
    public void Settings_OpenAndClose()
    {
        using var host = new AppHost();
        host.Open(host.WriteWorkspace("a.adversaria"));

        host.Shell.OpenSettingsCommand.Execute(null);
        Assert.True(host.Shell.IsSettingsOpen);
        host.Shell.CloseSettingsCommand.Execute(null);

        Assert.False(host.Shell.IsSettingsOpen);
    }

    /// <summary>After a crashed session the shell offers the backup, and restoring brings it back.</summary>
    [Fact]
    public void UncleanShutdown_OffersBackupAndRestoreWorks()
    {
        using var host = new AppHost();
        var path = host.WriteWorkspace(
            "a.adversaria",
            w => w.Library.Books.Add(new Book { Id = "b_1", Title = "Kept" })
        );
        host.Open(path);
        // The crash: an edit reaches the disk, but the session is never closed cleanly.
        host.Workspaces.Current!.Library.Books.Clear();
        host.Workspaces.Current.Save();

        using var next = new WorkspaceService(host.AppRoot, TimeSpan.FromHours(1));
        var shell = new MainWindowViewModel(
            next,
            host.Dialogs,
            host.Themes,
            host.Catalog,
            new Random(1),
            () => DateTime.Now
        );
        next.Open(path);

        Assert.True(shell.HasNotice);
        Assert.Equal("restore backup", shell.Notice!.ActionLabel);
        shell.RunNoticeActionCommand.Execute(null);

        Assert.Single(next.Current!.Library.Books);
        Assert.False(shell.HasNotice);
    }

    /// <summary>The collapsed sidebar flips the chevron and moves the seam toggle.</summary>
    [Fact]
    public void CollapsedSidebar_FlipsChevronAndSeam()
    {
        using var host = new AppHost();
        host.Open(host.WriteWorkspace("a.adversaria"));

        host.Shell.ToggleSidebarCommand.Execute(null);

        Assert.Equal(180, host.Shell.CollapseChevronAngle);
        Assert.Equal(72 - 14, host.Shell.SeamMargin.Left);
        Assert.Equal("expand sidebar", host.Shell.CollapseToggleLabel);
    }
}
