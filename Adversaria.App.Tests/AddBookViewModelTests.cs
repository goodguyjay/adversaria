using Adversaria.App.Tests.Support;
using Adversaria.App.ViewModels;
using Adversaria.Core.Catalog;
using Adversaria.Core.Covers;
using Adversaria.Core.Model;
using Adversaria.Core.Storage;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Adversaria.App.Tests;

public sealed class AddBookViewModelTests
{
    private static readonly BookSearchResult Penguin = new()
    {
        Title = "Crime and Punishment",
        Authors = ["Fyodor Dostoevsky"],
        Publisher = "Penguin Books",
        Translator = "Oliver Ready",
        OriginalLanguage = "russian",
        Year = 2015,
        Isbn13 = "9780143107637",
        Styles = ["fiction", "psychological"],
        CoverUrls = ["https://covers.test/broken.jpg", "https://covers.test/ok.jpg"],
        Sources = ["Google Books", "Open Library"],
    };

    /// <summary>Opens the sample library and creates the flow with substituted lookups.</summary>
    private static (AddBookViewModel Flow, INavigator Navigator, string Path) Create(AppHost host)
    {
        var path = host.WriteWorkspace("lib.adversaria", SampleLibrary.Fill);
        host.Open(path);
        var navigator = Substitute.For<INavigator>();
        host.Covers.FetchWebpAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Throws(new CoverException("no network in tests"));
        return (
            new AddBookViewModel(host.Workspaces, navigator, host.Dialogs, host.Catalog),
            navigator,
            path
        );
    }

    /// <summary>Makes the substituted search return the given results.</summary>
    private static void Returns(AppHost host, params BookSearchResult[] results) =>
        host
            .Search.SearchAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new BookSearchOutcome(results, [])));

    /// <summary>The search button needs text, and searching fills the result cards.</summary>
    [Fact]
    public async Task Search_ListsResults()
    {
        using var host = new AppHost();
        var (flow, _, _) = Create(host);
        Returns(host, Penguin);
        Assert.False(flow.SearchCommand.CanExecute(null));

        flow.SearchText = "  crime and punishment ";
        Assert.True(flow.SearchCommand.CanExecute(null));
        await flow.SearchCommand.ExecuteAsync(null);

        var card = Assert.Single(flow.Results);
        Assert.Equal("Crime and Punishment", card.Title);
        Assert.Equal("Fyodor Dostoevsky · 2015", card.AuthorLine);
        Assert.Equal("Penguin Books · trans. Oliver Ready", card.Edition);
        Assert.Equal("google books + open library", card.Sources);
        Assert.Equal("results for “crime and punishment”", flow.ResultsHeader);
        Assert.True(flow.HasResults);
        Assert.False(flow.IsSearching);
        await host
            .Search.Received(1)
            .SearchAsync("crime and punishment", Arg.Any<CancellationToken>());
    }

    /// <summary>No results and warnings produce guidance and the manual-entry hint.</summary>
    [Fact]
    public async Task Search_NoResults_ExplainsWhatToDo()
    {
        using var host = new AppHost();
        var (flow, _, _) = Create(host);
        host.Search.SearchAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(new BookSearchOutcome([], ["Google Books refused the request"]))
            );

        flow.SearchText = "zzz";
        await flow.SearchCommand.ExecuteAsync(null);

        Assert.Empty(flow.Results);
        Assert.Contains("no results", flow.StatusMessage);
        Assert.Contains("Google Books refused the request", flow.StatusMessage);
        Assert.Equal("", flow.ResultsHeader);
    }

    /// <summary>A new search replaces the old results.</summary>
    [Fact]
    public async Task Search_ReplacesPreviousResults()
    {
        using var host = new AppHost();
        var (flow, _, _) = Create(host);
        Returns(host, Penguin, Penguin with { Isbn13 = "9780000000002" });
        flow.SearchText = "a";
        await flow.SearchCommand.ExecuteAsync(null);
        Assert.Equal(2, flow.Results.Count);

        Returns(host, Penguin);
        await flow.SearchCommand.ExecuteAsync(null);

        Assert.Single(flow.Results);
    }

    /// <summary>Picking a result prefills the form and downloads the first working cover URL.</summary>
    [Fact]
    public async Task PickResult_PrefillsFormAndFetchesCover()
    {
        using var host = new AppHost();
        var (flow, _, _) = Create(host);
        var cover = SampleLibrary.WebpCover();
        host.Covers.FetchWebpAsync("https://covers.test/ok.jpg", Arg.Any<CancellationToken>())
            .Returns(cover);
        host.Covers.FetchWebpAsync("https://covers.test/broken.jpg", Arg.Any<CancellationToken>())
            .Throws(new CoverException("404"));
        Returns(host, Penguin);
        flow.SearchText = "crime";
        await flow.SearchCommand.ExecuteAsync(null);
        await flow.ThumbnailsTask;

        flow.Results[0].PickCommand.Execute(null);
        await flow.CoverTask;

        Assert.True(flow.IsFormStep);
        Assert.Equal("Crime and Punishment", flow.Title);
        Assert.Equal("Fyodor Dostoevsky", flow.Author);
        Assert.Equal("Penguin Books · trans. Oliver Ready", flow.Edition);
        Assert.Equal("russian", flow.OriginalLanguage);
        Assert.Equal(["fiction", "psychological"], flow.Styles.Select(s => s.Label));
        Assert.Equal(cover, flow.CoverWebp);
        Assert.False(flow.IsFetchingCover);
        Assert.Equal(ReadingStatus.Planned, flow.Status);
    }

    /// <summary>A cover already downloaded for the result card is reused instead of fetched again.</summary>
    [Fact]
    public async Task PickResult_ReusesThePreloadedCover()
    {
        using var host = new AppHost();
        var (flow, _, _) = Create(host);
        var cover = SampleLibrary.WebpCover();
        host.Covers.FetchWebpAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(cover);
        Returns(host, Penguin);
        flow.SearchText = "crime";
        await flow.SearchCommand.ExecuteAsync(null);
        await flow.ThumbnailsTask;
        host.Covers.ClearReceivedCalls();

        flow.Results[0].PickCommand.Execute(null);
        await flow.CoverTask;

        Assert.Equal(cover, flow.CoverWebp);
        await host
            .Covers.DidNotReceive()
            .FetchWebpAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    /// <summary>When every cover URL fails the form simply has no cover.</summary>
    [Fact]
    public async Task PickResult_WithBrokenCovers_LeavesNoCover()
    {
        using var host = new AppHost();
        var (flow, _, _) = Create(host);
        Returns(host, Penguin);
        flow.SearchText = "crime";
        await flow.SearchCommand.ExecuteAsync(null);
        await flow.ThumbnailsTask;

        flow.Results[0].PickCommand.Execute(null);
        await flow.CoverTask;

        Assert.Null(flow.CoverWebp);
        Assert.True(flow.NoCover);
        Assert.Equal("upload cover", flow.CoverButtonLabel);
        Assert.False(flow.IsFetchingCover);
    }

    /// <summary>Manual entry shows an empty form, and going back keeps the earlier results.</summary>
    [Fact]
    public async Task ManualEntry_ShowsBlankForm_AndBackKeepsResults()
    {
        using var host = new AppHost();
        var (flow, _, _) = Create(host);
        Returns(host, Penguin);
        flow.SearchText = "crime";
        await flow.SearchCommand.ExecuteAsync(null);

        flow.ManualEntryCommand.Execute(null);

        Assert.True(flow.IsFormStep);
        Assert.Equal("", flow.Title);
        Assert.Empty(flow.Styles);
        Assert.True(flow.NoCover);

        flow.BackToSearchCommand.Execute(null);

        Assert.True(flow.IsSearchStep);
        Assert.Single(flow.Results);
    }

    /// <summary>An author already in the library brings their nationality along; a typed one wins.</summary>
    [Fact]
    public void KnownAuthor_PrefillsNationality_UnlessTheUserTypedOne()
    {
        using var host = new AppHost();
        var (flow, _, _) = Create(host);
        flow.ManualEntryCommand.Execute(null);

        flow.Author = "fyodor dostoevsky";
        Assert.Equal("Russia", flow.Nationality);

        flow.Author = "Somebody New";
        Assert.Equal("", flow.Nationality);

        flow.Nationality = "Ireland";
        flow.Author = "Fyodor Dostoevsky";
        Assert.Equal("Ireland", flow.Nationality);
    }

    /// <summary>Style tags come from comma-separated input, ignoring blanks and duplicates, and can be removed.</summary>
    [Fact]
    public void StyleTags_AddAndRemove()
    {
        using var host = new AppHost();
        var (flow, _, _) = Create(host);
        flow.ManualEntryCommand.Execute(null);

        flow.StyleInput = " Absurdism, novella ,, ABSURDISM ";
        flow.AddStyleCommand.Execute(null);

        Assert.Equal(["absurdism", "novella"], flow.Styles.Select(s => s.Label));
        Assert.Equal("", flow.StyleInput);
        flow.Styles[0].RemoveCommand.Execute(null);
        Assert.Equal(["novella"], flow.Styles.Select(s => s.Label));
    }

    /// <summary>The status chips reveal the matching fields.</summary>
    [Fact]
    public void StatusChoices_RevealFields()
    {
        using var host = new AppHost();
        var (flow, _, _) = Create(host);
        flow.ManualEntryCommand.Execute(null);
        Assert.False(flow.ShowStarted);

        flow.StatusChoices.Single(s => s.Status == ReadingStatus.Finished)
            .PickCommand.Execute(null);
        Assert.True(flow.ShowStarted);
        Assert.True(flow.ShowFinished);
        Assert.False(flow.ShowReason);

        flow.StatusChoices.Single(s => s.Status == ReadingStatus.Abandoned)
            .PickCommand.Execute(null);
        Assert.True(flow.ShowReason);
        Assert.False(flow.ShowFinished);
    }

    /// <summary>Title and author are required, and bad dates are refused with a message.</summary>
    [Fact]
    public void Save_Validates()
    {
        using var host = new AppHost();
        var (flow, navigator, _) = Create(host);
        flow.ManualEntryCommand.Execute(null);

        flow.SaveCommand.Execute(null);
        Assert.Equal("a title is required.", flow.Error);
        flow.Title = "T";
        flow.SaveCommand.Execute(null);
        Assert.Equal("an author is required.", flow.Error);

        flow.Author = "A";
        flow.StatusChoices.Single(s => s.Status == ReadingStatus.Reading).PickCommand.Execute(null);
        flow.StartedInput = "someday";
        flow.SaveCommand.Execute(null);
        Assert.Contains("month and year", flow.Error);
        Assert.True(flow.HasError);

        navigator.DidNotReceive().ShowBook(Arg.Any<string>());
        Assert.Equal(10, host.Workspaces.Current!.Library.Books.Count);
    }

    /// <summary>Saving writes the book, a new author and the cover, persists, and opens the book.</summary>
    [Fact]
    public async Task Save_WritesBookAuthorAndCover()
    {
        using var host = new AppHost();
        var (flow, navigator, path) = Create(host);
        var cover = SampleLibrary.WebpCover();
        host.Covers.FetchWebpAsync("https://covers.test/ok.jpg", Arg.Any<CancellationToken>())
            .Returns(cover);
        Returns(
            host,
            Penguin with
            {
                CoverUrls = ["https://covers.test/ok.jpg"],
                Authors = ["Clarice Lispector"],
            }
        );
        flow.SearchText = "x";
        await flow.SearchCommand.ExecuteAsync(null);
        await flow.ThumbnailsTask;
        flow.Results[0].PickCommand.Execute(null);
        await flow.CoverTask;

        flow.Title = "  The Hour of the Star ";
        flow.Nationality = "Brazil";
        flow.OriginalLanguage = " portuguese ";
        flow.StatusChoices.Single(s => s.Status == ReadingStatus.Finished)
            .PickCommand.Execute(null);
        flow.StartedInput = "Oct 2026";
        flow.FinishedInput = "2026-11";
        flow.SaveCommand.Execute(null);
        host.Workspaces.Flush();

        var saved = Workspace.Open(path);
        var book = saved.Library.Books.Last();
        Assert.Equal("The Hour of the Star", book.Title);
        Assert.Equal("clarice-lispector", book.AuthorId);
        Assert.Equal("portuguese", book.OriginalLanguage);
        Assert.Equal("Penguin Books · trans. Oliver Ready", book.Edition);
        Assert.Equal(["fiction", "psychological"], book.Styles);
        Assert.Equal(ReadingStatus.Finished, book.Status);
        Assert.Equal("2026-10", book.StartedAt);
        Assert.Equal("2026-11", book.FinishedAt);
        Assert.Null(book.AbandonedReason);
        Assert.Matches("^b_[0-9a-z]{10}$", book.Id);
        Assert.Equal("Clarice Lispector", saved.Library.Authors["clarice-lispector"].Name);
        Assert.Equal("Brazil", saved.Library.Authors["clarice-lispector"].Nationality);
        Assert.Equal(cover, saved.GetCover(book.Id));
        navigator.Received().ShowBook(book.Id);
    }

    /// <summary>An existing author is reused, typing a nationality updates that author record.</summary>
    [Fact]
    public void Save_ReusesExistingAuthor()
    {
        using var host = new AppHost();
        var (flow, _, _) = Create(host);
        flow.ManualEntryCommand.Execute(null);
        flow.Title = "Notes from Underground";
        flow.Author = "Fyodor Dostoevsky";
        flow.Nationality = "Russian Empire";

        flow.SaveCommand.Execute(null);

        var library = host.Workspaces.Current!.Library;
        Assert.Equal(11, library.Books.Count);
        Assert.Equal(9, library.Authors.Count);
        Assert.Equal("Russian Empire", library.Authors["fyodor-dostoevsky"].Nationality);
        Assert.Equal("fyodor-dostoevsky", library.Books.Last().AuthorId);
    }

    /// <summary>Saving without touching the nationality keeps the known author's one.</summary>
    [Fact]
    public void Save_KeepsKnownNationality()
    {
        using var host = new AppHost();
        var (flow, _, _) = Create(host);
        flow.ManualEntryCommand.Execute(null);
        flow.Title = "Notes from Underground";
        flow.Author = "Fyodor Dostoevsky";

        flow.SaveCommand.Execute(null);

        Assert.Equal(
            "Russia",
            host.Workspaces.Current!.Library.Authors["fyodor-dostoevsky"].Nationality
        );
    }

    /// <summary>An abandoned book keeps its reason. A planned book keeps no dates.</summary>
    [Fact]
    public void Save_AppliesStatusRules()
    {
        using var host = new AppHost();
        var (flow, _, _) = Create(host);
        flow.ManualEntryCommand.Execute(null);
        flow.Title = "Dropped";
        flow.Author = "Someone";
        flow.StatusChoices.Single(s => s.Status == ReadingStatus.Abandoned)
            .PickCommand.Execute(null);
        flow.StartedInput = "Jan 2026";
        flow.AbandonedReason = " too long ";

        flow.SaveCommand.Execute(null);

        var dropped = host.Workspaces.Current!.Library.Books.Last();
        Assert.Equal("2026-01", dropped.StartedAt);
        Assert.Equal("too long", dropped.AbandonedReason);
        Assert.Null(dropped.FinishedAt);
    }

    /// <summary>Cancel returns to the library without adding anything.</summary>
    [Fact]
    public void Cancel_ReturnsToLibrary()
    {
        using var host = new AppHost();
        var (flow, navigator, _) = Create(host);

        flow.CancelCommand.Execute(null);

        navigator.Received().ShowLibrary();
        Assert.Equal(10, host.Workspaces.Current!.Library.Books.Count);
    }

    /// <summary>The shell wires the flow into navigation and a saved book becomes the current page.</summary>
    [Fact]
    public void Shell_AddBookFlow_EndsOnTheNewBook()
    {
        using var host = new AppHost();
        host.Open(host.WriteWorkspace("lib.adversaria", SampleLibrary.Fill));

        host.Shell.ShowAddBook();
        var flow = Assert.IsType<AddBookViewModel>(host.Shell.CurrentPage);
        flow.ManualEntryCommand.Execute(null);
        flow.Title = "Brand New";
        flow.Author = "New Author";
        flow.SaveCommand.Execute(null);

        var detail = Assert.IsType<BookDetailViewModel>(host.Shell.CurrentPage);
        Assert.Equal("Brand New", detail.Title);
    }
}
