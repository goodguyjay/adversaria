using Adversaria.App.Controls;
using Adversaria.App.Services;
using Adversaria.App.Tests.Support;
using Adversaria.App.ViewModels;
using Adversaria.App.Views;
using Adversaria.Core.Model;
using Adversaria.Core.Storage;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NSubstitute;

namespace Adversaria.App.Tests;

public sealed class UsabilityTests
{
    /// <summary>Opens the sample library with one annotated, replied-to book and shows its page.</summary>
    private static (AppHost Host, BookDetailViewModel Detail, string Path) OpenBook()
    {
        var host = new AppHost();
        var path = host.WriteWorkspace(
            "lib.adversaria",
            w =>
            {
                SampleLibrary.Fill(w);
                w.Library.Books[0].Annotations =
                [
                    new Annotation
                    {
                        Id = "a_1",
                        Title = "Rationalization",
                        Label = "insight",
                        Note = "He rationalizes the crime.",
                        CreatedAt = new DateTime(2026, 10, 3, 12, 0, 0, DateTimeKind.Utc),
                        Replies =
                        [
                            new Reply
                            {
                                Id = "r_1",
                                Label = "note",
                                Text = "First reply.",
                                CreatedAt = new DateTime(2026, 10, 4, 12, 0, 0, DateTimeKind.Utc),
                            },
                            new Reply
                            {
                                Id = "r_2",
                                Label = "note",
                                Text = "Second reply.",
                                CreatedAt = new DateTime(2026, 10, 5, 12, 0, 0, DateTimeKind.Utc),
                            },
                        ],
                    },
                ];
            }
        );
        host.Open(path);
        host.Shell.ShowBook("b_crime");
        return (host, (BookDetailViewModel)host.Shell.CurrentPage!, path);
    }

    /// <summary>Opens the first annotation's modal.</summary>
    private static AnnotationModalViewModel OpenModal(BookDetailViewModel detail)
    {
        detail.Annotations!.Items[0].OpenCommand.Execute(null);
        return detail.Annotations.OpenNote!;
    }

    /// <summary>A reply can be edited in place, the new text is saved, empty text is refused, cancel discards.</summary>
    [Fact]
    public void Reply_CanBeEdited()
    {
        var (host, detail, path) = OpenBook();
        using var _ = host;
        var modal = OpenModal(detail);
        var reply = modal.Replies[0];

        reply.StartEditCommand.Execute(null);
        Assert.True(reply.IsEditing);
        Assert.False(reply.IsViewing);
        Assert.Equal("First reply.", reply.EditText);

        reply.EditText = "   ";
        Assert.False(reply.CanSaveEdit);
        reply.SaveEditCommand.Execute(null);
        Assert.True(reply.IsEditing);

        reply.EditText = "Edited reply.";
        reply.SaveEditCommand.Execute(null);
        host.Workspaces.Flush();
        Assert.False(reply.IsEditing);
        Assert.Equal("Edited reply.", reply.Text);
        Assert.Equal(
            "Edited reply.",
            Workspace.Open(path).Library.Books[0].Annotations[0].Replies[0].Text
        );

        modal.Replies[1].StartEditCommand.Execute(null);
        modal.Replies[1].EditText = "discard me";
        modal.Replies[1].CancelEditCommand.Execute(null);
        Assert.Equal("Second reply.", modal.Replies[1].Text);
    }

    /// <summary>Deleting a reply asks first, can be canceled, and then removes it for good.</summary>
    [Fact]
    public void Reply_DeleteNeedsConfirmation()
    {
        var (host, detail, path) = OpenBook();
        using var _ = host;
        var modal = OpenModal(detail);

        modal.Replies[0].AskDeleteCommand.Execute(null);
        Assert.True(modal.Replies[0].IsConfirmingDelete);
        modal.Replies[0].CancelDeleteCommand.Execute(null);
        Assert.Equal(2, modal.Replies.Count);

        modal.Replies[0].AskDeleteCommand.Execute(null);
        modal.Replies[0].ConfirmDeleteCommand.Execute(null);
        host.Workspaces.Flush();

        Assert.Equal(["Second reply."], modal.Replies.Select(r => r.Text));
        Assert.Equal("1 note on this", detail.Annotations!.Items[0].ReplySummary);
        Assert.Single(Workspace.Open(path).Library.Books[0].Annotations[0].Replies);
    }

    /// <summary>Escape backs out one layer at a time: reply edit, delete confirmation, note edit, then closes the note.</summary>
    [Fact]
    public void Escape_BacksOutOneLayerAtATime()
    {
        var (host, detail, _) = OpenBook();
        using var _ = host;
        var modal = OpenModal(detail);
        modal.Replies[0].StartEditCommand.Execute(null);
        modal.StartEditCommand.Execute(null);

        Assert.True(host.Shell.HandleEscape());
        Assert.False(modal.Replies[0].IsEditing);
        Assert.True(modal.IsEditing);

        Assert.True(host.Shell.HandleEscape());
        Assert.False(modal.IsEditing);
        Assert.True(detail.Annotations!.HasOpenNote);

        modal.AskDeleteCommand.Execute(null);
        Assert.True(host.Shell.HandleEscape());
        Assert.False(modal.IsConfirmingDelete);

        Assert.True(host.Shell.HandleEscape());
        Assert.False(detail.Annotations.HasOpenNote);
        Assert.False(host.Shell.HandleEscape());
    }

    /// <summary>Escape closes the settings dialog first, and the cover picker when nothing else is open.</summary>
    [Fact]
    public async Task Escape_ClosesSettingsAndCoverPicker()
    {
        var (host, detail, _) = OpenBook();
        using var _ = host;
        host.Search.SearchAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new Adversaria.Core.Catalog.BookSearchOutcome([], [])));

        host.Shell.OpenSettingsCommand.Execute(null);
        Assert.True(host.Shell.HandleEscape());
        Assert.False(host.Shell.IsSettingsOpen);

        await detail.CoverPicker!.ToggleCommand.ExecuteAsync(null);
        Assert.True(detail.CoverPicker.IsOpen);
        Assert.True(host.Shell.HandleEscape());
        Assert.False(detail.CoverPicker.IsOpen);
    }

    /// <summary>The Escape key pressed in the real window closes the open note, even with focus elsewhere.</summary>
    [AvaloniaFact]
    public void EscapeKey_InTheWindow_ClosesTheNoteDialog()
    {
        var (host, detail, _) = OpenBook();
        using var _ = host;
        var window = new MainWindow
        {
            DataContext = host.Shell,
            Width = 1280,
            Height = 900,
        };
        window.Show();
        OpenModal(detail);
        window.UpdateLayout();

        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);

        Assert.False(detail.Annotations!.HasOpenNote);
    }

    /// <summary>The sidebar width is clamped, remembered in the file and restored on open.</summary>
    [Fact]
    public void Sidebar_WidthIsClampedAndPersisted()
    {
        using var host = new AppHost();
        var path = host.WriteWorkspace("a.adversaria");
        host.Open(path);
        Assert.Equal(240, host.Shell.SidebarWidth);

        host.Shell.SetSidebarWidth(320);
        Assert.Equal(320, host.Shell.SidebarWidth);
        Assert.Equal(320 - 14, host.Shell.SeamMargin.Left);
        Assert.Equal(320 - 3, host.Shell.ResizeHandleMargin.Left);

        host.Shell.SetSidebarWidth(5000);
        Assert.Equal(MainWindowViewModel.MaxSidebarWidth, host.Shell.SidebarWidth);
        host.Shell.SetSidebarWidth(10);
        Assert.Equal(MainWindowViewModel.MinSidebarWidth, host.Shell.SidebarWidth);

        host.Shell.SetSidebarWidth(310);
        host.Workspaces.Flush();
        Assert.Equal(310, Workspace.Open(path).State.SidebarWidth);
        host.Workspaces.Close();
        host.Open(path);
        Assert.Equal(310, host.Shell.SidebarWidth);
    }

    /// <summary>Collapsed, the sidebar keeps its fixed rail width and ignores resizing. Expanding restores the chosen width.</summary>
    [Fact]
    public void Sidebar_CollapsedIgnoresResizing()
    {
        using var host = new AppHost();
        host.Open(host.WriteWorkspace("a.adversaria"));
        host.Shell.SetSidebarWidth(350);

        host.Shell.ToggleSidebarCommand.Execute(null);
        host.Shell.SetSidebarWidth(260);
        Assert.Equal(72, host.Shell.SidebarWidth);

        host.Shell.ToggleSidebarCommand.Execute(null);
        Assert.Equal(350, host.Shell.SidebarWidth);
    }

    /// <summary>Dragging the sidebar's edge handle with the mouse widens it.</summary>
    [AvaloniaFact]
    public void Sidebar_CanBeResizedByDragging()
    {
        using var host = new AppHost();
        var window = new MainWindow
        {
            DataContext = host.Shell,
            Width = 1280,
            Height = 800,
        };
        window.Show();
        host.Open(host.WriteWorkspace("a.adversaria"));
        window.UpdateLayout();
        var handle = window
            .GetVisualDescendants()
            .OfType<Thumb>()
            .First(t => t.Name == "SidebarResizer");
        var start = handle.TranslatePoint(new Point(handle.Bounds.Width / 2, 200), window)!.Value;

        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(new Point(start.X + 60, start.Y));
        window.MouseMove(new Point(start.X + 100, start.Y));
        window.MouseUp(new Point(start.X + 100, start.Y), MouseButton.Left);

        Assert.InRange(host.Shell.SidebarWidth, 320, 345);
    }

    /// <summary>Column count and width follow the space available, filling the whole row.</summary>
    [Theory]
    [InlineData(1000, 200, 20, 4, 235)]
    [InlineData(1020, 200, 20, 4, 240)]
    [InlineData(150, 200, 20, 1, 150)]
    [InlineData(2000, 200, 28, 8, 225.5)]
    public void ResponsiveGrid_ComputesColumns(
        double available,
        double min,
        double spacing,
        int columns,
        double itemWidth
    )
    {
        var result = ResponsiveGrid.Compute(available, min, spacing);

        Assert.Equal(columns, result.Columns);
        Assert.Equal(itemWidth, result.ItemWidth, 6);
    }

    /// <summary>The grid lays children out in equal columns that together span the full width.</summary>
    [AvaloniaFact]
    public void ResponsiveGrid_FillsTheWidth()
    {
        var grid = new ResponsiveGrid { MinItemWidth = 200, Spacing = 20 };
        for (var i = 0; i < 5; i++)
            grid.Children.Add(new Border { Height = 50 });

        grid.Measure(new Size(1000, double.PositiveInfinity));
        grid.Arrange(new Rect(0, 0, 1000, grid.DesiredSize.Height));

        var first = grid.Children[0].Bounds;
        var fourth = grid.Children[3].Bounds;
        var fifth = grid.Children[4].Bounds;
        Assert.Equal(235, first.Width, 6);
        Assert.Equal(1000, fourth.Right, 6);
        Assert.Equal(0, fifth.X);
        Assert.Equal(70, fifth.Y);
        Assert.Equal(120, grid.DesiredSize.Height);
    }

    /// <summary>A 2:3 cover box derives its height from whatever width it is given.</summary>
    [AvaloniaFact]
    public void AspectRatioBox_KeepsTheRatio()
    {
        var box = new AspectRatioBox { Ratio = 1.5, Child = new Border() };

        box.Measure(new Size(220, double.PositiveInfinity));

        Assert.Equal(new Size(220, 330), box.DesiredSize);
    }

    /// <summary>The library grid uses the whole width: tiles widen as the window does.</summary>
    [AvaloniaFact]
    public void LibraryGrid_UsesTheFullWidth()
    {
        var themes = new ThemeService();
        themes.Apply(ThemeCatalog.ModernDark, "#cf8a5f");
        using var host = new AppHost(themes: themes);
        host.Open(host.WriteWorkspace("a.adversaria", SampleLibrary.Fill));
        var window = new MainWindow
        {
            DataContext = host.Shell,
            Width = 1500,
            Height = 900,
        };
        window.Show();
        window.UpdateLayout();

        var grid = window.GetVisualDescendants().OfType<ResponsiveGrid>().First();
        var rightmost = grid.Children.Where(c => c.Bounds.Y < 1).Max(c => c.Bounds.Right);

        Assert.True(grid.Children.Count(c => c.Bounds.Y < 1) >= 5);
        Assert.Equal(grid.Bounds.Width, rightmost, 2.0);
    }
}
