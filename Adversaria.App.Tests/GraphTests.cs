using Adversaria.App.Controls;
using Adversaria.App.Tests.Support;
using Adversaria.App.ViewModels;
using Adversaria.Core.Graph;
using Avalonia;
using NSubstitute;

namespace Adversaria.App.Tests;

public sealed class GraphTests
{
    /// <summary>Opens the sample library and builds the graph page.</summary>
    private static (GraphViewModel Graph, INavigator Navigator) Create(
        AppHost host,
        string? nodeId = null
    )
    {
        host.Open(host.WriteWorkspace("lib.adversaria", SampleLibrary.Fill));
        var navigator = Substitute.For<INavigator>();
        return (new GraphViewModel(host.Workspaces, navigator, nodeId), navigator);
    }

    /// <summary>The page derives the graph and lays every node out.</summary>
    [Fact]
    public void Graph_IsDerivedAndLaidOut()
    {
        using var host = new AppHost();
        var (graph, _) = Create(host);

        Assert.False(graph.IsEmpty);
        Assert.Equal(graph.Graph.Nodes.Count, graph.Layout.Count);
        Assert.Equal(9, graph.Graph.Nodes.Count(n => n.Kind == GraphNodeKind.Author));
        Assert.False(graph.HasSelection);
    }

    /// <summary>An author's panel shows nationality, styles and book count, and links to their books.</summary>
    [Fact]
    public void Select_Author_FillsThePanel()
    {
        using var host = new AppHost();
        var (graph, navigator) = Create(host);

        graph.Select("author:fyodor-dostoevsky");

        var info = graph.Selected!;
        Assert.True(graph.HasSelection);
        Assert.Equal("author:fyodor-dostoevsky", graph.SelectedId);
        Assert.Equal("Fyodor Dostoevsky", info.Title);
        Assert.Equal("author", info.KindLabel);
        Assert.Equal("Russia · existentialism, novella, philosophical fiction", info.Subtitle);
        Assert.Equal("2 books in your library", info.CountText);
        Assert.Equal(["Crime and Punishment", "White Nights"], info.Books.Select(b => b.Title));
        info.Books[1].OpenCommand.Execute(null);
        navigator.Received().ShowBook("b_whitenights");
    }

    /// <summary>Nationality and style panels list the authors they connect.</summary>
    [Fact]
    public void Select_NationalityAndStyle_ListAuthors()
    {
        using var host = new AppHost();
        var (graph, _) = Create(host);

        graph.Select("nationality:japan");
        Assert.Equal("Haruki Murakami, Kazuo Ishiguro", graph.Selected!.Subtitle);
        Assert.Equal("2 books in your library", graph.Selected.CountText);

        graph.Select("style:absurdism");
        Assert.Equal("Albert Camus, Franz Kafka", graph.Selected!.Subtitle);
        Assert.Equal("style", graph.Selected.KindLabel);
    }

    /// <summary>A node with a single book says "1 book". A long book list is truncated with a count.</summary>
    [Fact]
    public void Select_PluralisesAndTruncates()
    {
        using var host = new AppHost();
        var (graph, _) = Create(host);
        graph.Select("author:albert-camus");
        Assert.Equal("1 book in your library", graph.Selected!.CountText);

        host.Workspaces.Current!.Library.Authors["prolific"] = new Core.Model.Author
        {
            Name = "Prolific",
            Nationality = "Peru",
        };
        for (var i = 0; i < 9; i++)
        {
            host.Workspaces.Current.Library.Books.Add(
                new Core.Model.Book
                {
                    Id = $"p{i}",
                    Title = $"Book {i}",
                    AuthorId = "prolific",
                }
            );
        }

        var again = new GraphViewModel(
            host.Workspaces,
            Substitute.For<INavigator>(),
            "author:prolific"
        );
        Assert.Equal(6, again.Selected!.Books.Count);
        Assert.True(again.Selected.HasHiddenBooks);
        Assert.Equal("and 3 more", again.Selected.HiddenBooksText);
    }

    /// <summary>Unknown ids clear the selection, a preselected node is selected on creation.</summary>
    [Fact]
    public void Select_UnknownAndPreselected()
    {
        using var host = new AppHost();
        var (graph, _) = Create(host, "style:novella");
        Assert.Equal("novella", graph.Selected!.Title);

        graph.Select("style:does-not-exist");
        Assert.False(graph.HasSelection);
        Assert.Null(graph.SelectedId);

        var ignored = new GraphViewModel(host.Workspaces, Substitute.For<INavigator>(), "nope");
        Assert.False(ignored.HasSelection);
    }

    /// <summary>Search highlights nodes whose label contains the text; clearing it removes the highlight.</summary>
    [Fact]
    public void Search_HighlightsMatches()
    {
        using var host = new AppHost();
        var (graph, _) = Create(host);

        graph.SearchText = "  FICTION ";

        Assert.Equal(
            [
                "style:historical fiction",
                "style:literary fiction",
                "style:philosophical fiction",
                "style:speculative fiction",
            ],
            graph.MatchIds!.Order()
        );
        graph.SearchText = "";
        Assert.Null(graph.MatchIds);
    }

    /// <summary>Pressing enter in the search box selects the first match and asks to center on it.</summary>
    [Fact]
    public void Search_Enter_JumpsToTheFirstMatch()
    {
        using var host = new AppHost();
        var (graph, _) = Create(host);
        var centered = new List<string>();
        graph.CenterRequested += (_, id) => centered.Add(id);

        graph.SearchText = "kafka";
        graph.JumpToMatchCommand.Execute(null);
        graph.SearchText = "zzz";
        graph.JumpToMatchCommand.Execute(null);

        Assert.Equal("author:franz-kafka", graph.SelectedId);
        Assert.Equal(["author:franz-kafka"], centered);
    }

    /// <summary>A preselected node is centred once the page asks for the initial centring.</summary>
    [Fact]
    public void InitialCenter_UsesThePreselection()
    {
        using var host = new AppHost();
        var (graph, _) = Create(host, "author:albert-camus");
        var centered = new List<string>();
        graph.CenterRequested += (_, id) => centered.Add(id);

        graph.RequestInitialCenter();
        graph.ClearSelectionCommand.Execute(null);
        graph.RequestInitialCenter();

        Assert.Equal(["author:albert-camus"], centered);
        Assert.False(graph.HasSelection);
    }

    /// <summary>An empty library gives an empty page.</summary>
    [Fact]
    public void EmptyLibrary_IsEmpty()
    {
        using var host = new AppHost();
        host.Open(host.WriteWorkspace("empty.adversaria"));

        var graph = new GraphViewModel(host.Workspaces, Substitute.For<INavigator>(), null);

        Assert.True(graph.IsEmpty);
        Assert.Empty(graph.Layout);
    }

    /// <summary>"view full graph" from a book opens the graph with its author selected.</summary>
    [Fact]
    public void Shell_ShowGraph_PreselectsTheNode()
    {
        using var host = new AppHost();
        host.Open(host.WriteWorkspace("lib.adversaria", SampleLibrary.Fill));

        host.Shell.ShowBook("b_crime");
        ((BookDetailViewModel)host.Shell.CurrentPage!).ViewGraphCommand.Execute(null);

        var graph = Assert.IsType<GraphViewModel>(host.Shell.CurrentPage);
        Assert.Equal("author:fyodor-dostoevsky", graph.SelectedId);
        Assert.Equal(AppSection.Graph, host.Shell.ActiveSection);
    }

    /// <summary>Screen and world coordinates convert back and forth.</summary>
    [Fact]
    public void Viewport_ConvertsCoordinates()
    {
        var viewport = new GraphViewport();
        viewport.PanBy(30, -10);
        viewport.ZoomAt(new Point(100, 100), 2);

        var screen = viewport.ToScreen(new LayoutPoint(50, 60));
        var world = viewport.ToWorld(screen);

        Assert.Equal(50, world.X, 6);
        Assert.Equal(60, world.Y, 6);
    }

    /// <summary>Zooming keeps the point under the cursor fixed and respects the limits.</summary>
    [Fact]
    public void Viewport_ZoomKeepsThePointerFixed_AndClamps()
    {
        var viewport = new GraphViewport();
        var pointer = new Point(250, 130);
        var before = viewport.ToWorld(pointer);

        viewport.ZoomAt(pointer, 1.5);
        var after = viewport.ToWorld(pointer);

        Assert.Equal(before.X, after.X, 6);
        Assert.Equal(before.Y, after.Y, 6);
        for (var i = 0; i < 40; i++)
            viewport.ZoomAt(pointer, 2);
        Assert.Equal(GraphViewport.MaxZoom, viewport.Zoom);
        for (var i = 0; i < 80; i++)
            viewport.ZoomAt(pointer, 0.5);
        Assert.Equal(GraphViewport.MinZoom, viewport.Zoom);
    }

    /// <summary>Fitting centers the bounding box and never zooms in past 1.6.</summary>
    [Fact]
    public void Viewport_FitCentresTheGraph()
    {
        var viewport = new GraphViewport();
        var points = new[] { new LayoutPoint(100, 100), new LayoutPoint(500, 300) };

        viewport.Fit(points, new Size(1000, 600));

        var centre = viewport.ToScreen(new LayoutPoint(300, 200));
        Assert.Equal(500, centre.X, 6);
        Assert.Equal(300, centre.Y, 6);
        Assert.True(viewport.Zoom <= 1.6);
        var topLeft = viewport.ToScreen(points[0]);
        Assert.True(topLeft.X >= 0 && topLeft.Y >= 0);

        viewport.Fit([], new Size(1000, 600));
        Assert.Equal(1, viewport.Zoom);
    }

    /// <summary>Centring puts a world point in the middle of the control.</summary>
    [Fact]
    public void Viewport_CenterOn()
    {
        var viewport = new GraphViewport();

        viewport.CenterOn(new LayoutPoint(700, 400), new Size(800, 600));

        var screen = viewport.ToScreen(new LayoutPoint(700, 400));
        Assert.Equal(400, screen.X, 6);
        Assert.Equal(300, screen.Y, 6);
    }

    /// <summary>Hit testing returns the nearest node within its radius, or nothing.</summary>
    [Fact]
    public void Viewport_HitTestFindsTheNearestNode()
    {
        using var host = new AppHost();
        var (graph, _) = Create(host);
        var viewport = new GraphViewport();
        var layout = new Dictionary<string, LayoutPoint>
        {
            ["a"] = new(100, 100),
            ["b"] = new(110, 100),
        };
        var nodes = new[]
        {
            new GraphNode("a", GraphNodeKind.Author, "A", []),
            new GraphNode("b", GraphNodeKind.Author, "B", []),
        };

        Assert.Equal("a", viewport.HitTest(new Point(101, 100), nodes, layout, _ => 12));
        Assert.Equal("b", viewport.HitTest(new Point(109, 100), nodes, layout, _ => 12));
        Assert.Null(viewport.HitTest(new Point(300, 300), nodes, layout, _ => 12));
        Assert.NotNull(graph);
    }
}
