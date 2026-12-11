using Adversaria.App.Tests.Support;
using Adversaria.App.ViewModels;
using Adversaria.Core.Graph;
using Adversaria.Core.Model;
using Adversaria.Core.Storage;
using NSubstitute;

namespace Adversaria.App.Tests;

public sealed class BookDetailViewModelTests
{
    /// <summary>Opens the sample library and returns the detail page of one book.</summary>
    private static (BookDetailViewModel Detail, string Path, INavigator Navigator) Open(
        AppHost host,
        string bookId
    )
    {
        var path = host.WriteWorkspace("lib.adversaria", SampleLibrary.Fill);
        host.Open(path);
        var navigator = Substitute.For<INavigator>();
        var detail = new BookDetailViewModel(
            host.Workspaces,
            navigator,
            host.Dialogs,
            host.Catalog,
            bookId
        );
        return (detail, path, navigator);
    }

    /// <summary>Static metadata is exposed for display.</summary>
    [Fact]
    public void Metadata_IsExposed()
    {
        using var host = new AppHost();
        var (detail, _, _) = Open(host, "b_crime");

        Assert.True(detail.IsFound);
        Assert.Equal("Crime and Punishment", detail.Title);
        Assert.Equal("Fyodor Dostoevsky", detail.AuthorName);
        Assert.Equal("Fyodor Dostoevsky · Russia", detail.AuthorLine);
        Assert.Equal(["philosophical fiction", "existentialism"], detail.Styles);
        Assert.True(detail.HasStyles);
        Assert.False(detail.HasCover);
    }

    /// <summary>An unknown id is reported rather than throwing.</summary>
    [Fact]
    public void UnknownBook_IsNotFound()
    {
        using var host = new AppHost();
        var (detail, _, _) = Open(host, "b_missing");

        Assert.False(detail.IsFound);
        Assert.Equal("", detail.Title);
    }

    /// <summary>The shell falls back to the library when asked for an unknown book.</summary>
    [Fact]
    public void Shell_UnknownBook_ShowsLibrary()
    {
        using var host = new AppHost();
        host.Open(host.WriteWorkspace("lib.adversaria", SampleLibrary.Fill));

        host.Shell.ShowBook("b_missing");
        Assert.IsType<LibraryViewModel>(host.Shell.CurrentPage);

        host.Shell.ShowBook("b_crime");
        Assert.IsType<BookDetailViewModel>(host.Shell.CurrentPage);
        Assert.Equal(AppSection.Library, host.Shell.ActiveSection);
    }

    /// <summary>Each status shows only its relevant fields.</summary>
    [Theory]
    [InlineData("b_siddhartha", false, false, false)] // planned
    [InlineData("b_lightness", true, false, false)] // reading
    [InlineData("b_crime", true, true, false)] // finished
    [InlineData("b_trial", true, false, true)] // abandoned
    public void StatusFields_AreShownOnlyWhenRelevant(
        string id,
        bool started,
        bool finished,
        bool reason
    )
    {
        using var host = new AppHost();
        var (detail, _, _) = Open(host, id);

        Assert.Equal(started, detail.ShowStarted);
        Assert.Equal(finished, detail.ShowFinished);
        Assert.Equal(reason, detail.ShowReason);
        Assert.Equal(started, detail.ShowDatesDisplay);
    }

    /// <summary>Picking a status updates the book, clears stale fields and persists.</summary>
    [Fact]
    public void PickStatus_UpdatesBookAndPersists()
    {
        using var host = new AppHost();
        var (detail, path, _) = Open(host, "b_crime");

        detail
            .StatusChoices.Single(s => s.Status == ReadingStatus.Reading)
            .PickCommand.Execute(null);
        host.Workspaces.Flush();

        Assert.True(detail.StatusChoices.Single(s => s.Status == ReadingStatus.Reading).IsActive);
        Assert.False(detail.StatusChoices.Single(s => s.Status == ReadingStatus.Finished).IsActive);
        Assert.False(detail.ShowFinished);
        var saved = Workspace.Open(path).Library.Books.Single(b => b.Id == "b_crime");
        Assert.Equal(ReadingStatus.Reading, saved.Status);
        Assert.Equal("2026-02", saved.StartedAt);
        Assert.Null(saved.FinishedAt);
    }

    /// <summary>Switching away and back within the page restores the cleared dates.</summary>
    [Fact]
    public void PickStatus_BackAndForth_RestoresDates()
    {
        using var host = new AppHost();
        var (detail, _, _) = Open(host, "b_crime");

        detail
            .StatusChoices.Single(s => s.Status == ReadingStatus.Planned)
            .PickCommand.Execute(null);
        Assert.Null(detail.Book.StartedAt);
        detail
            .StatusChoices.Single(s => s.Status == ReadingStatus.Finished)
            .PickCommand.Execute(null);

        Assert.Equal("2026-02", detail.Book.StartedAt);
        Assert.Equal("2026-03", detail.Book.FinishedAt);
    }

    /// <summary>The abandon reason is editable only while abandoned, saved as you type and cleared otherwise.</summary>
    [Fact]
    public void AbandonedReason_IsSavedAndClearedWithStatus()
    {
        using var host = new AppHost();
        var (detail, path, _) = Open(host, "b_trial");

        detail.AbandonedReason = "too bleak";
        host.Workspaces.Flush();
        Assert.Equal(
            "too bleak",
            Workspace.Open(path).Library.Books.Single(b => b.Id == "b_trial").AbandonedReason
        );

        detail
            .StatusChoices.Single(s => s.Status == ReadingStatus.Reading)
            .PickCommand.Execute(null);
        Assert.Null(detail.Book.AbandonedReason);
        detail.AbandonedReason = "ignored";
        Assert.Null(detail.Book.AbandonedReason);
    }

    /// <summary>Editing dates validates the month text and saves the normalized form.</summary>
    [Fact]
    public void DatesEditor_ValidatesAndSaves()
    {
        using var host = new AppHost();
        var (detail, path, _) = Open(host, "b_crime");

        detail.ToggleDatesEditCommand.Execute(null);
        Assert.True(detail.IsEditingDates);
        Assert.True(detail.ShowDatesEditor);
        Assert.Equal("Feb 2026", detail.StartedInput);

        detail.StartedInput = "someday";
        detail.ToggleDatesEditCommand.Execute(null);
        Assert.True(detail.IsEditingDates);
        Assert.NotEmpty(detail.DatesError);

        detail.StartedInput = "january 2025";
        detail.FinishedInput = "2025-03";
        detail.ToggleDatesEditCommand.Execute(null);
        host.Workspaces.Flush();

        Assert.False(detail.IsEditingDates);
        Assert.Equal("Jan 2025", detail.StartedText);
        Assert.Equal("Mar 2025", detail.FinishedText);
        var saved = Workspace.Open(path).Library.Books.Single(b => b.Id == "b_crime");
        Assert.Equal("2025-01", saved.StartedAt);
        Assert.Equal("2025-03", saved.FinishedAt);
    }

    /// <summary>Clearing a date field stores null and shows a dash.</summary>
    [Fact]
    public void DatesEditor_EmptyInputClearsTheDate()
    {
        using var host = new AppHost();
        var (detail, _, _) = Open(host, "b_crime");

        detail.ToggleDatesEditCommand.Execute(null);
        detail.FinishedInput = "";
        detail.ToggleDatesEditCommand.Execute(null);

        Assert.Null(detail.Book.FinishedAt);
        Assert.Equal("—", detail.FinishedText);
    }

    /// <summary>Ratings accept whole numbers 0 to 10 or nothing, and reject the rest.</summary>
    [Fact]
    public void RatingEditor_ValidatesAndSaves()
    {
        using var host = new AppHost();
        var (detail, path, _) = Open(host, "b_siddhartha");
        Assert.Equal("not rated", detail.RatingText);

        detail.ToggleRatingEditCommand.Execute(null);
        detail.RatingInput = "11";
        detail.ToggleRatingEditCommand.Execute(null);
        Assert.True(detail.IsEditingRating);
        Assert.NotEmpty(detail.RatingError);

        detail.RatingInput = "abc";
        detail.ToggleRatingEditCommand.Execute(null);
        Assert.True(detail.IsEditingRating);

        detail.RatingInput = "8";
        detail.ToggleRatingEditCommand.Execute(null);
        host.Workspaces.Flush();
        Assert.False(detail.IsEditingRating);
        Assert.Equal("8 / 10", detail.RatingText);
        Assert.Equal(
            8,
            Workspace.Open(path).Library.Books.Single(b => b.Id == "b_siddhartha").Rating
        );

        detail.ToggleRatingEditCommand.Execute(null);
        detail.RatingInput = "";
        detail.ToggleRatingEditCommand.Execute(null);
        Assert.Null(detail.Book.Rating);
        Assert.Equal("not rated", detail.RatingText);
    }

    /// <summary>The rating is available regardless of status, including planned.</summary>
    [Fact]
    public void Rating_IsAlwaysAvailable()
    {
        using var host = new AppHost();
        var (detail, _, _) = Open(host, "b_siddhartha");

        Assert.True(detail.ShowRatingDisplay);
        Assert.Equal(ReadingStatus.Planned, detail.Status);
    }

    /// <summary>Connections list the author, nationality, styles and related books.</summary>
    [Fact]
    public void Connections_ListNodesAndRelatedBooks()
    {
        using var host = new AppHost();
        var (detail, _, navigator) = Open(host, "b_crime");
        var connections = detail.Connections!;

        Assert.Equal(
            ["Fyodor Dostoevsky", "Russia", "philosophical fiction", "existentialism"],
            connections.Nodes.Select(n => n.Label)
        );
        Assert.Equal("Russia, philosophical fiction and existentialism", connections.Summary);
        var related = connections.RelatedBooks.ToDictionary(r => r.Title, r => r.Reason);
        Assert.Equal("same author", related["White Nights"]);
        Assert.Equal("existentialism", related["The Unbearable Lightness of Being"]);
        Assert.Equal("philosophical fiction", related["Siddhartha"]);
        Assert.DoesNotContain("The Stranger", related.Keys);

        connections.Nodes[1].OpenCommand.Execute(null);
        navigator.Received().ShowGraph(GraphNodeId.Nationality("Russia"));
        connections.RelatedBooks.First(r => r.Title == "White Nights").OpenCommand.Execute(null);
        navigator.Received().ShowBook("b_whitenights");
    }

    /// <summary>A book with no nationality and no styles says it has no connections yet.</summary>
    [Fact]
    public void Connections_WithoutLinks_SaySo()
    {
        using var host = new AppHost();
        host.Open(
            host.WriteWorkspace(
                "lib.adversaria",
                w =>
                {
                    w.Library.Authors["x"] = new Author { Name = "X" };
                    w.Library.Books.Add(
                        new Book
                        {
                            Id = "b_1",
                            Title = "Alone",
                            AuthorId = "x",
                        }
                    );
                }
            )
        );
        var detail = new BookDetailViewModel(
            host.Workspaces,
            Substitute.For<INavigator>(),
            host.Dialogs,
            host.Catalog,
            "b_1"
        );

        Assert.False(detail.Connections!.HasConnections);
        Assert.StartsWith("no connections yet", detail.Connections.Summary);
        Assert.Equal("X", detail.AuthorLine);
    }

    /// <summary>Back returns to the library, tabs switch, and the graph link preselects the author.</summary>
    [Fact]
    public void Commands_Navigate()
    {
        using var host = new AppHost();
        var (detail, _, navigator) = Open(host, "b_crime");

        detail.BackCommand.Execute(null);
        detail.ShowConnectionsCommand.Execute(null);
        Assert.True(detail.IsConnectionsTab);
        Assert.False(detail.IsAnnotationsTab);
        detail.ShowAnnotationsCommand.Execute(null);
        detail.ViewGraphCommand.Execute(null);

        navigator.Received().ShowLibrary();
        navigator.Received().ShowGraph("author:fyodor-dostoevsky");
        Assert.True(detail.IsAnnotationsTab);
    }
}
