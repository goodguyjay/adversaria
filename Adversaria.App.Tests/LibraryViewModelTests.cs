using Adversaria.App.Tests.Support;
using Adversaria.App.ViewModels;
using Adversaria.Core.Model;
using Avalonia.Headless.XUnit;
using NSubstitute;

namespace Adversaria.App.Tests;

public sealed class LibraryViewModelTests
{
    /// <summary>Opens the sample library in a host and returns the page view model.</summary>
    private static LibraryViewModel Open(AppHost host, INavigator? navigator = null)
    {
        host.Open(host.WriteWorkspace("lib.adversaria", SampleLibrary.Fill));
        return new LibraryViewModel(host.Workspaces, navigator ?? Substitute.For<INavigator>());
    }

    /// <summary>Every book shows up in library order with its author and first style tag.</summary>
    [Fact]
    public void Books_AreListedWithAuthorAndTag()
    {
        using var host = new AppHost();
        var library = Open(host);

        Assert.Equal(10, library.Books.Count);
        Assert.Equal("Crime and Punishment", library.Books[0].Title);
        Assert.Equal("Fyodor Dostoevsky", library.Books[0].AuthorName);
        Assert.Equal("philosophical fiction", library.Books[0].Tag);
        Assert.True(library.HasBooks);
        Assert.False(library.IsEmpty);
    }

    /// <summary>An empty workspace shows the empty state.</summary>
    [Fact]
    public void EmptyWorkspace_IsEmpty()
    {
        using var host = new AppHost();
        host.Open(host.WriteWorkspace("empty.adversaria"));
        var library = new LibraryViewModel(host.Workspaces, Substitute.For<INavigator>());

        Assert.True(library.IsEmpty);
        Assert.False(library.HasNoMatches);
        Assert.Empty(library.Books);
    }

    /// <summary>Genre chips are the distinct styles, sorted.</summary>
    [Fact]
    public void GenreChips_AreDistinctSortedStyles()
    {
        using var host = new AppHost();
        var library = Open(host);

        var labels = library.Filters.GenreChips.Select(c => c.Label).ToList();

        Assert.Equal(
            [
                "absurdism",
                "existentialism",
                "historical fiction",
                "literary fiction",
                "novella",
                "philosophical fiction",
                "philosophy",
                "speculative fiction",
            ],
            labels
        );
    }

    /// <summary>Toggling a genre keeps only books with that style. Two genres match either.</summary>
    [Fact]
    public void GenreFilter_MatchesAnySelectedStyle()
    {
        using var host = new AppHost();
        var library = Open(host);

        library.Filters.GenreChips.Single(c => c.Label == "absurdism").ToggleCommand.Execute(null);
        Assert.Equal(["The Stranger", "The Trial"], library.Books.Select(b => b.Title));

        library.Filters.GenreChips.Single(c => c.Label == "novella").ToggleCommand.Execute(null);
        Assert.Equal(
            ["The Stranger", "The Trial", "White Nights"],
            library.Books.Select(b => b.Title)
        );
        Assert.True(library.Filters.IsFiltering);
    }

    /// <summary>Status chips filter by reading status and combine with genres using AND.</summary>
    [Fact]
    public void StatusFilter_CombinesWithGenres()
    {
        using var host = new AppHost();
        var library = Open(host);

        library.Filters.StatusChips.Single(c => c.Label == "planned").ToggleCommand.Execute(null);
        Assert.Equal(3, library.Books.Count);

        library
            .Filters.GenreChips.Single(c => c.Label == "philosophical fiction")
            .ToggleCommand.Execute(null);
        Assert.Equal(["Siddhartha"], library.Books.Select(b => b.Title));
    }

    /// <summary>Search matches title or author, ignoring case.</summary>
    [Theory]
    [InlineData("trial", new[] { "The Trial" })]
    [InlineData("DOSTOEVSKY", new[] { "Crime and Punishment", "White Nights" })]
    [InlineData("  moscow ", new[] { "A Gentleman in Moscow" })]
    public void Search_MatchesTitleOrAuthor(string text, string[] expected)
    {
        using var host = new AppHost();
        var library = Open(host);

        library.Filters.SearchText = text;

        Assert.Equal(expected, library.Books.Select(b => b.Title));
    }

    /// <summary>Filters that hide everything are reported, and clearing them restores the grid.</summary>
    [Fact]
    public void NoMatches_IsReportedAndClearable()
    {
        using var host = new AppHost();
        var library = Open(host);

        library.Filters.SearchText = "zzzz";
        Assert.True(library.HasNoMatches);
        Assert.False(library.IsEmpty);

        library.Filters.SearchText = "";
        Assert.False(library.HasNoMatches);
        Assert.Equal(10, library.Books.Count);
    }

    /// <summary>A refresh rebuilds the tiles but keeps the active filters.</summary>
    [Fact]
    public void Refresh_KeepsActiveFilters()
    {
        using var host = new AppHost();
        var library = Open(host);
        library.Filters.GenreChips.Single(c => c.Label == "absurdism").ToggleCommand.Execute(null);

        host.Workspaces.Current!.Library.Books.Add(
            new Book
            {
                Id = "b_new",
                Title = "The Myth of Sisyphus",
                AuthorId = "albert-camus",
                Styles = ["absurdism"],
            }
        );
        library.Refresh();

        Assert.Equal(3, library.Books.Count);
        Assert.True(library.Filters.GenreChips.Single(c => c.Label == "absurdism").IsActive);
    }

    /// <summary>Clicking a tile opens that book, and the add button starts the add flow.</summary>
    [Fact]
    public void Commands_Navigate()
    {
        using var host = new AppHost();
        var navigator = Substitute.For<INavigator>();
        var library = Open(host, navigator);

        library.Books[2].OpenCommand.Execute(null);
        library.AddBookCommand.Execute(null);

        navigator.Received().ShowBook("b_stranger");
        navigator.Received().ShowAddBook();
    }

    /// <summary>A stored WebP cover is decoded for its tile; other books fall back to a gradient.</summary>
    [AvaloniaFact]
    public void Cards_DecodeCoversOrFallBack()
    {
        using var host = new AppHost();
        host.Open(
            host.WriteWorkspace(
                "lib.adversaria",
                w =>
                {
                    SampleLibrary.Fill(w);
                    w.SetCover("b_crime", SampleLibrary.WebpCover());
                    w.SetCover("b_trial", [1, 2, 3, 4]);
                }
            )
        );
        var library = new LibraryViewModel(host.Workspaces, Substitute.For<INavigator>());

        var crime = library.Books.Single(b => b.Id == "b_crime");
        var trial = library.Books.Single(b => b.Id == "b_trial");
        var stranger = library.Books.Single(b => b.Id == "b_stranger");

        Assert.True(crime.HasCover);
        Assert.False(trial.HasCover);
        Assert.False(stranger.HasCover);
        Assert.NotNull(stranger.CoverFallback);
    }
}
