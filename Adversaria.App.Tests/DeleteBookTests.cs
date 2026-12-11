using Adversaria.App.Tests.Support;
using Adversaria.App.ViewModels;
using Adversaria.App.Views;
using Adversaria.Core.Model;
using Adversaria.Core.Storage;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;

namespace Adversaria.App.Tests;

public sealed class DeleteBookTests
{
    /// <summary>Opens the sample library and shows one book's page through the shell.</summary>
    private static (AppHost Host, BookDetailViewModel Detail, string Path) Open(
        string bookId,
        Adversaria.App.Services.IThemeApplier? themes = null
    )
    {
        var host = new AppHost(themes: themes);
        var path = host.WriteWorkspace(
            "lib.adversaria",
            w =>
            {
                SampleLibrary.Fill(w);
                w.Library.Books.Single(b => b.Id == "b_crime").Annotations =
                [
                    new Annotation
                    {
                        Id = "a_1",
                        Label = "note",
                        Note = "one",
                    },
                    new Annotation
                    {
                        Id = "a_2",
                        Label = "note",
                        Note = "two",
                    },
                ];
                w.SetCover("b_crime", SampleLibrary.WebpCover());
            }
        );
        host.Open(path);
        host.Shell.ShowBook(bookId);
        return (host, (BookDetailViewModel)host.Shell.CurrentPage!, path);
    }

    /// <summary>The confirmation names the book and counts the annotations that go with it.</summary>
    [Theory]
    [InlineData(
        "b_crime",
        "Delete “Crime and Punishment” from your library? All annotations will be deleted. This cannot be undone."
    )]
    [InlineData(
        "b_trial",
        "Delete “The Trial” from your library? All annotations will be deleted. This cannot be undone."
    )]
    public void DeleteWarning_DescribesWhatIsLost(string bookId, string expected)
    {
        var (host, detail, _) = Open(bookId);
        using var _ = host;

        Assert.Equal(expected, detail.DeleteWarning);
    }

    /// <summary>Nothing happens until the user confirms, and cancelling backs out.</summary>
    [Fact]
    public void Delete_NeedsConfirmation()
    {
        var (host, detail, _) = Open("b_crime");
        using var _ = host;

        detail.AskDeleteCommand.Execute(null);
        Assert.True(detail.IsConfirmingDelete);
        detail.CancelDeleteCommand.Execute(null);

        Assert.False(detail.IsConfirmingDelete);
        Assert.Equal(10, host.Workspaces.Current!.Library.Books.Count);
        Assert.IsType<BookDetailViewModel>(host.Shell.CurrentPage);
    }

    /// <summary>Confirming removes the book, its cover and its saved data, and returns to the library.</summary>
    [Fact]
    public void ConfirmDelete_RemovesTheBookAndShowsTheLibrary()
    {
        var (host, detail, path) = Open("b_crime");
        using var _ = host;

        detail.AskDeleteCommand.Execute(null);
        detail.ConfirmDeleteCommand.Execute(null);
        host.Workspaces.Flush();

        var library = Assert.IsType<LibraryViewModel>(host.Shell.CurrentPage);
        Assert.Equal(9, library.Books.Count);
        Assert.DoesNotContain(library.Books, b => b.Id == "b_crime");
        var saved = Workspace.Open(path);
        Assert.DoesNotContain(saved.Library.Books, b => b.Id == "b_crime");
        Assert.False(saved.HasCover("b_crime"));
        Assert.True(saved.Library.Authors.ContainsKey("fyodor-dostoevsky"));
    }

    /// <summary>Deleting an author's only book also removes the author from the library and the graph.</summary>
    [Fact]
    public void ConfirmDelete_OfAnOnlyBook_RemovesTheAuthorFromTheGraph()
    {
        var (host, detail, _) = Open("b_stranger");
        using var _ = host;

        detail.AskDeleteCommand.Execute(null);
        detail.ConfirmDeleteCommand.Execute(null);

        Assert.False(host.Workspaces.Current!.Library.Authors.ContainsKey("albert-camus"));
        host.Shell.ShowGraphSectionCommand.Execute(null);
        var graph = (GraphViewModel)host.Shell.CurrentPage!;
        Assert.Null(graph.Graph.Find("author:albert-camus"));
    }

    /// <summary>Escape cancels a pending delete confirmation instead of leaving the page.</summary>
    [Fact]
    public void Escape_CancelsTheConfirmation()
    {
        var (host, detail, _) = Open("b_crime");
        using var _ = host;
        detail.AskDeleteCommand.Execute(null);

        Assert.True(host.Shell.HandleEscape());

        Assert.False(detail.IsConfirmingDelete);
        Assert.Equal(10, host.Workspaces.Current!.Library.Books.Count);
        Assert.False(host.Shell.HandleEscape());
    }

    /// <summary>The page offers a delete button first, and the warning only after it is pressed.</summary>
    [AvaloniaFact]
    public void Page_ShowsTheButtonThenTheWarning()
    {
        var themes = new Adversaria.App.Services.ThemeService();
        themes.Apply("modern-dark", "#cf8a5f");
        var (host, detail, _) = Open("b_crime", themes);
        using var _ = host;
        var window = new MainWindow
        {
            DataContext = host.Shell,
            Width = 1280,
            Height = 1300,
        };
        window.Show();
        window.UpdateLayout();

        string[] Texts() =>
            window
                .GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(t => t.IsEffectivelyVisible)
                .Select(t => t.Text ?? "")
                .ToArray();
        bool ButtonVisible(string label) =>
            window
                .GetVisualDescendants()
                .OfType<Button>()
                .Any(b => b.IsEffectivelyVisible && Equals(b.Content, label));

        Assert.True(ButtonVisible("delete book"));
        Assert.DoesNotContain(detail.DeleteWarning, Texts());

        detail.AskDeleteCommand.Execute(null);
        window.UpdateLayout();
        Screenshots.Capture(window, "delete-book");

        Assert.False(ButtonVisible("delete book"));
        Assert.Contains(detail.DeleteWarning, Texts());
        Assert.True(ButtonVisible("delete"));
    }
}
