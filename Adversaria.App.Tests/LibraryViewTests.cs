using Adversaria.App.Services;
using Adversaria.App.Tests.Support;
using Adversaria.App.ViewModels;
using Adversaria.App.Views;
using Adversaria.Core.Catalog;
using Adversaria.Core.Model;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NSubstitute;

namespace Adversaria.App.Tests;

public sealed class LibraryViewTests
{
    /// <summary>Shows a window around a host that already has the sample library open.</summary>
    private static (AppHost Host, MainWindow Window) Show()
    {
        var themes = new ThemeService();
        themes.Apply(ThemeCatalog.ModernDark, "#cf8a5f");
        var host = new AppHost(themes: themes);
        var window = new MainWindow
        {
            DataContext = host.Shell,
            Width = 1280,
            Height = 900,
        };
        window.Show();
        host.Open(
            host.WriteWorkspace(
                "lib.adversaria",
                w =>
                {
                    SampleLibrary.Fill(w);
                    w.SetCover("b_crime", SampleLibrary.WebpCover(tint: 120));
                    w.SetCover("b_stranger", SampleLibrary.WebpCover(tint: 60));
                    w.Library.Books[0].Annotations.Clear();
                    w.Library.Books[0].Rating = 9;
                    w.State.UserName = "Jay";
                }
            )
        );
        return (host, window);
    }

    /// <summary>The grid shows one tile per book with covers and fallbacks.</summary>
    [AvaloniaFact]
    public void Library_RendersTiles()
    {
        var (host, window) = Show();
        using var _ = host;

        Screenshots.Capture(window, "library");

        var texts = window
            .GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible)
            .Select(t => t.Text)
            .ToList();
        Assert.Contains("Crime and Punishment", texts);
        Assert.Contains("A Gentleman in Moscow", texts);
        Assert.Contains(
            "+ new book",
            window.GetVisualDescendants().OfType<Button>().Select(b => b.Content)
        );
        Assert.Equal(
            2,
            window
                .GetVisualDescendants()
                .OfType<Image>()
                .Count(i => i.IsEffectivelyVisible && i.Source is not null)
        );
    }

    /// <summary>The detail page renders metadata, status pills and the tabs.</summary>
    [AvaloniaFact]
    public void BookDetail_RendersMetadataAndStatus()
    {
        var (host, window) = Show();
        using var _ = host;

        host.Shell.ShowBook("b_crime");
        Screenshots.Capture(window, "book-detail");

        var texts = window
            .GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible)
            .Select(t => t.Text)
            .ToList();
        Assert.Contains("Fyodor Dostoevsky · Russia", texts);
        Assert.Contains("9 / 10", texts);
        Assert.Contains("Feb 2026", texts);
        Assert.Contains("Mar 2026", texts);
    }

    /// <summary>The abandoned state shows the reason box instead of a finish date.</summary>
    [AvaloniaFact]
    public void BookDetail_AbandonedShowsReason()
    {
        var (host, window) = Show();
        using var _ = host;

        host.Shell.ShowBook("b_trial");
        Screenshots.Capture(window, "book-detail-abandoned");

        var texts = window
            .GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible)
            .Select(t => t.Text)
            .ToList();
        Assert.Contains("WHY YOU STOPPED", texts);
        Assert.DoesNotContain("FINISHED", texts);
    }

    /// <summary>The annotation list, composer and modal render with their content.</summary>
    [AvaloniaFact]
    public void BookDetail_AnnotationsAndModal_Render()
    {
        var (host, window) = Show();
        using var _ = host;
        var book = host.Workspaces.Current!.Library.Books[0];
        book.Annotations =
        [
            new Annotation
            {
                Id = "a_1",
                Title = "Raskolnikov's rationalization",
                Label = "insight",
                Page = "82",
                CreatedAt = new DateTime(2026, 10, 3, 12, 0, 0, DateTimeKind.Utc),
                Note =
                    "He rationalizes the crime before he even commits it — the guilt seems to build across chapters, not in one instant.",
                Replies =
                [
                    new Reply
                    {
                        Id = "r_1",
                        Label = "cross-reference",
                        Text = "Ties into the Porfiry interrogation note below too.",
                        CreatedAt = new DateTime(2026, 10, 4, 12, 0, 0, DateTimeKind.Utc),
                    },
                ],
            },
            new Annotation
            {
                Id = "a_2",
                Label = "cross-reference",
                Page = "140",
                CreatedAt = new DateTime(2026, 10, 7, 12, 0, 0, DateTimeKind.Utc),
                Note = "Compare with Camus's absurd later.",
            },
            new Annotation
            {
                Id = "a_3",
                Title = "On guilt",
                Label = "quote",
                Page = "310",
                CreatedAt = new DateTime(2026, 10, 14, 12, 0, 0, DateTimeKind.Utc),
                Quote = "the weight of what I've done follows me closer than my own shadow.",
            },
            new Annotation
            {
                Id = "a_4",
                Label = "question",
                Page = "365",
                CreatedAt = new DateTime(2026, 10, 19, 12, 0, 0, DateTimeKind.Utc),
                Note = "Is Porfiry's interrogation a game, or genuine curiosity?",
            },
            new Annotation
            {
                Id = "a_5",
                Title = "On confession",
                Label = "insight",
                Page = "405",
                CreatedAt = new DateTime(2026, 10, 21, 12, 0, 0, DateTimeKind.Utc),
                Note = "This reframes confession as performance.",
                Quote = "confession, he thought, was not an unburdening.",
            },
        ];
        host.Shell.ShowBook("b_crime");
        var detail = (BookDetailViewModel)host.Shell.CurrentPage!;
        detail.Annotations!.ToggleComposerCommand.Execute(null);
        Screenshots.Capture(window, "annotations-composer");

        detail.Annotations.ToggleComposerCommand.Execute(null);
        detail.Annotations.Items[0].OpenCommand.Execute(null);
        Screenshots.Capture(window, "annotation-modal");

        var texts = window
            .GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible)
            .Select(t => t.Text)
            .ToList();
        Assert.Contains("NOTES ON THIS NOTE", texts);
        Assert.Contains("Ties into the Porfiry interrogation note below too.", texts);
    }

    /// <summary>The two add-book steps render with results, a fetched cover and the prefilled form.</summary>
    [AvaloniaFact]
    public async Task AddBook_RendersBothSteps()
    {
        var (host, window) = Show();
        using var _ = host;
        var cover = SampleLibrary.WebpCover(tint: 100);
        host.Covers.FetchWebpAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(cover);
        host.Search.SearchAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    new BookSearchOutcome(
                        [
                            new BookSearchResult
                            {
                                Title = "The Hour of the Star",
                                Authors = ["Clarice Lispector"],
                                Publisher = "New Directions",
                                Translator = "Benjamin Moser",
                                Year = 2011,
                                CoverUrls = ["https://c/1"],
                                Styles = ["existentialism", "philosophical fiction"],
                                Sources = ["Google Books", "Open Library"],
                            },
                            new BookSearchResult
                            {
                                Title = "The Hour of the Star",
                                Authors = ["Clarice Lispector"],
                                Publisher = "Penguin Classics",
                                Translator = "Giovanni Pontiero",
                                Year = 1992,
                                CoverUrls = ["https://c/2"],
                                Sources = ["Open Library"],
                            },
                        ],
                        [
                            "Google Books refused the request (its shared quota is used up); add your own API key in settings to use it",
                        ]
                    )
                )
            );

        host.Shell.ShowAddBook();
        var flow = (AddBookViewModel)host.Shell.CurrentPage!;
        flow.SearchText = "the hour of the star";
        await flow.SearchCommand.ExecuteAsync(null);
        await flow.ThumbnailsTask;
        Screenshots.Capture(window, "add-book-search");

        flow.Results[0].PickCommand.Execute(null);
        await flow.CoverTask;
        Screenshots.Capture(window, "add-book-form");

        var texts = window
            .GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible)
            .Select(t => t.Text)
            .ToList();
        Assert.Contains("add a book", texts);
        Assert.Contains("READING STATUS", texts);
        Assert.NotNull(flow.CoverWebp);
    }

    /// <summary>The graph page draws nodes, the legend and the selected-node panel.</summary>
    [AvaloniaFact]
    public void Graph_Renders()
    {
        var (host, window) = Show();
        using var _ = host;

        host.Shell.ShowGraphSectionCommand.Execute(null);
        var graph = (GraphViewModel)host.Shell.CurrentPage!;
        graph.Select("author:fyodor-dostoevsky");
        Screenshots.SettleGraph(window);
        Screenshots.Capture(window, "graph-selected");

        graph.Select(null);
        graph.SearchText = "fiction";
        Screenshots.SettleGraph(window);
        Screenshots.Capture(window, "graph-search");

        var texts = window
            .GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible)
            .Select(t => t.Text)
            .ToList();
        Assert.Contains("connections graph", texts);
        Assert.Contains("nationality", texts);
    }

    /// <summary>The connections tab lists the nodes this book links to.</summary>
    [AvaloniaFact]
    public void BookDetail_ConnectionsTab_RendersLinks()
    {
        var (host, window) = Show();
        using var _ = host;

        host.Shell.ShowBook("b_crime");
        ((BookDetailViewModel)host.Shell.CurrentPage!).ShowConnectionsCommand.Execute(null);
        Screenshots.Capture(window, "book-detail-connections");

        var texts = window
            .GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible)
            .Select(t => t.Text)
            .ToList();
        Assert.Contains("Russia", texts);
        Assert.Contains("White Nights", texts);
    }
}
