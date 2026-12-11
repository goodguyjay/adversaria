using Adversaria.Core.Catalog;
using NSubstitute;

namespace Adversaria.Core.Tests.Catalog;

public sealed class BookSearchServiceTests
{
    /// <summary>Creates a catalog substitute that returns the given results.</summary>
    private static IBookCatalog Catalog(string name, params BookSearchResult[] results)
    {
        var catalog = Substitute.For<IBookCatalog>();
        catalog.Name.Returns(name);
        catalog
            .SearchAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<BookSearchResult>>(results));
        return catalog;
    }

    /// <summary>Creates a catalog substitute that fails with the given message.</summary>
    private static IBookCatalog Failing(string name, string message)
    {
        var catalog = Substitute.For<IBookCatalog>();
        catalog.Name.Returns(name);
        catalog
            .SearchAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<IReadOnlyList<BookSearchResult>>>(_ =>
                throw new CatalogException(message)
            );
        return catalog;
    }

    /// <summary>The same ISBN from two catalogs becomes one result combining their strengths.</summary>
    [Fact]
    public async Task SameIsbn_IsMergedAcrossCatalogs()
    {
        var google = Catalog(
            "Google Books",
            new BookSearchResult
            {
                Title = "Crime and Punishment",
                Authors = ["Fyodor Dostoevsky"],
                Publisher = "Penguin",
                Isbn13 = "9780143107637",
                Styles = ["fiction"],
                CoverUrls = ["https://g/cover"],
                Sources = ["Google Books"],
            }
        );
        var openLibrary = Catalog(
            "Open Library",
            new BookSearchResult
            {
                Title = "Crime and punishment",
                Authors = ["Fiódor Dostoievski"],
                Publisher = "Penguin Books",
                Isbn13 = "9780143107637",
                Translator = "Oliver Ready",
                OriginalLanguage = "russian",
                CoverUrls = ["https://ol/cover"],
                Sources = ["Open Library"],
            }
        );
        var service = new BookSearchService([google, openLibrary]);

        var outcome = await service.SearchAsync("crime and punishment");

        var merged = Assert.Single(outcome.Results);
        Assert.Equal("Crime and Punishment", merged.Title);
        Assert.Equal("Fyodor Dostoevsky", merged.Author);
        Assert.Equal("Penguin", merged.Publisher);
        Assert.Equal("Oliver Ready", merged.Translator);
        Assert.Equal("russian", merged.OriginalLanguage);
        Assert.Equal(["fiction"], merged.Styles);
        Assert.Equal(["https://g/cover", "https://ol/cover"], merged.CoverUrls);
        Assert.Equal(["Google Books", "Open Library"], merged.Sources);
        Assert.Empty(outcome.Warnings);
    }

    /// <summary>Results without an ISBN merge when title, author and publisher agree loosely.</summary>
    [Fact]
    public async Task NoIsbn_MergesOnTitleAuthorPublisher()
    {
        var a = Catalog(
            "A",
            new BookSearchResult
            {
                Title = "The Trial",
                Authors = ["Franz Kafka"],
                Publisher = "Schocken",
                Sources = ["A"],
            }
        );
        var b = Catalog(
            "B",
            new BookSearchResult
            {
                Title = "THE TRIAL!",
                Authors = ["franz kafka"],
                Publisher = "Schocken",
                Translator = "Breon Mitchell",
                Sources = ["B"],
            }
        );

        var outcome = await new BookSearchService([a, b]).SearchAsync("trial");

        var merged = Assert.Single(outcome.Results);
        Assert.Equal("Breon Mitchell", merged.Translator);
    }

    /// <summary>Different editions stay separate; confirmed ones rank first, then catalog order.</summary>
    [Fact]
    public async Task Ordering_ConfirmedEditionsFirst()
    {
        var google = Catalog(
            "Google Books",
            new BookSearchResult
            {
                Title = "G only",
                Isbn13 = "9780000000001",
                Sources = ["Google Books"],
            },
            new BookSearchResult
            {
                Title = "Both",
                Isbn13 = "9780000000002",
                Sources = ["Google Books"],
            }
        );
        var openLibrary = Catalog(
            "Open Library",
            new BookSearchResult
            {
                Title = "Both",
                Isbn13 = "9780000000002",
                Sources = ["Open Library"],
            },
            new BookSearchResult
            {
                Title = "OL only",
                Isbn13 = "9780000000003",
                Sources = ["Open Library"],
            }
        );

        var outcome = await new BookSearchService([google, openLibrary]).SearchAsync("x");

        Assert.Equal(["Both", "G only", "OL only"], outcome.Results.Select(r => r.Title));
    }

    /// <summary>One failing catalog only adds a warning; both failing gives no results and two warnings.</summary>
    [Fact]
    public async Task FailingCatalog_AddsWarningOnly()
    {
        var good = Catalog(
            "Open Library",
            new BookSearchResult { Title = "Found", Sources = ["Open Library"] }
        );
        var bad = Failing("Google Books", "Google Books refused the request");

        var partial = await new BookSearchService([bad, good]).SearchAsync("x");
        var none = await new BookSearchService([
            bad,
            Failing("Open Library", "couldn't reach Open Library"),
        ]).SearchAsync("x");

        Assert.Equal(["Found"], partial.Results.Select(r => r.Title));
        Assert.Equal(["Google Books refused the request"], partial.Warnings);
        Assert.Empty(none.Results);
        Assert.Equal(2, none.Warnings.Count);
    }

    /// <summary>A blank query does nothing, and the result list is capped.</summary>
    [Fact]
    public async Task BlankQuery_IsEmpty_AndResultsAreCapped()
    {
        var many = Catalog(
            "A",
            Enumerable
                .Range(0, 25)
                .Select(i => new BookSearchResult
                {
                    Title = $"Book {i}",
                    Isbn13 = $"97800000000{i:D2}",
                    Sources = ["A"],
                })
                .ToArray()
        );
        var service = new BookSearchService([many]);

        var blank = await service.SearchAsync("   ");
        var capped = await service.SearchAsync("book");

        Assert.Empty(blank.Results);
        await many.DidNotReceive().SearchAsync("   ", Arg.Any<CancellationToken>());
        Assert.Equal(10, capped.Results.Count);
    }

    /// <summary>The query is trimmed before it reaches the catalogs.</summary>
    [Fact]
    public async Task Query_IsTrimmed()
    {
        var catalog = Catalog("A");

        await new BookSearchService([catalog]).SearchAsync("  hello  ");

        await catalog.Received(1).SearchAsync("hello", Arg.Any<CancellationToken>());
    }
}
