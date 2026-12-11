using Adversaria.Core.Graph;
using Adversaria.Core.Model;

namespace Adversaria.Core.Tests.Graph;

public sealed class GraphTests
{
    /// <summary>A small library with shared nationalities and styles.</summary>
    private static Library Sample()
    {
        var library = new Library();
        library.Authors["fyodor-dostoevsky"] = new Author
        {
            Name = "Fyodor Dostoevsky",
            Nationality = "Russia",
        };
        library.Authors["albert-camus"] = new Author
        {
            Name = "Albert Camus",
            Nationality = "France",
        };
        library.Authors["franz-kafka"] = new Author
        {
            Name = "Franz Kafka",
            Nationality = "Czechoslovakia",
        };
        library.Authors["mystery"] = new Author { Name = "Anonymous" };
        library.Books.Add(
            new Book
            {
                Id = "b1",
                Title = "Crime",
                AuthorId = "fyodor-dostoevsky",
                Styles = ["philosophical fiction", "existentialism"],
            }
        );
        library.Books.Add(
            new Book
            {
                Id = "b2",
                Title = "White Nights",
                AuthorId = "fyodor-dostoevsky",
                Styles = ["novella", "existentialism"],
            }
        );
        library.Books.Add(
            new Book
            {
                Id = "b3",
                Title = "The Stranger",
                AuthorId = "albert-camus",
                Styles = ["absurdism", "Existentialism"],
            }
        );
        library.Books.Add(
            new Book
            {
                Id = "b4",
                Title = "The Trial",
                AuthorId = "franz-kafka",
                Styles = ["absurdism"],
            }
        );
        return library;
    }

    /// <summary>Returns the ids of the edges as sorted "a|b" strings for easy comparison.</summary>
    private static List<string> EdgeKeys(GraphModel graph) =>
        graph
            .Edges.Select(e =>
                string.CompareOrdinal(e.From, e.To) < 0 ? $"{e.From}|{e.To}" : $"{e.To}|{e.From}"
            )
            .Order()
            .ToList();

    /// <summary>Nodes are authors, then nationalities, then styles, each in alphabetical order.</summary>
    [Fact]
    public void Build_EmitsAuthorsNationalitiesAndStyles()
    {
        var graph = GraphBuilder.Build(Sample());

        Assert.Equal(
            [
                "Albert Camus",
                "Anonymous",
                "Franz Kafka",
                "Fyodor Dostoevsky",
                "Czechoslovakia",
                "France",
                "Russia",
                "absurdism",
                "existentialism",
                "novella",
                "philosophical fiction",
            ],
            graph.Nodes.Select(n => n.Label)
        );
        Assert.Equal(4, graph.Nodes.Count(n => n.Kind == GraphNodeKind.Author));
        Assert.Equal(3, graph.Nodes.Count(n => n.Kind == GraphNodeKind.Nationality));
        Assert.Equal(4, graph.Nodes.Count(n => n.Kind == GraphNodeKind.Style));
    }

    /// <summary>Edges join an author to their nationality and to each style on their books.</summary>
    [Fact]
    public void Build_ConnectsAuthorsToNationalityAndStyles()
    {
        var graph = GraphBuilder.Build(Sample());

        Assert.Equal(
            new[]
            {
                "author:albert-camus|nationality:france",
                "author:albert-camus|style:absurdism",
                "author:albert-camus|style:existentialism",
                "author:franz-kafka|nationality:czechoslovakia",
                "author:franz-kafka|style:absurdism",
                "author:fyodor-dostoevsky|nationality:russia",
                "author:fyodor-dostoevsky|style:existentialism",
                "author:fyodor-dostoevsky|style:novella",
                "author:fyodor-dostoevsky|style:philosophical fiction",
            }.Order(StringComparer.Ordinal),
            EdgeKeys(graph)
        );
    }

    /// <summary>The same style on two of an author's books yields one edge, and casing merges nodes.</summary>
    [Fact]
    public void Build_DeduplicatesEdgesAndStylesIgnoringCase()
    {
        var graph = GraphBuilder.Build(Sample());

        Assert.Single(graph.Nodes, n => n.Id == "style:existentialism");
        Assert.Equal(
            1,
            graph.Edges.Count(e =>
                e.From == "author:fyodor-dostoevsky" && e.To == "style:existentialism"
            )
        );
        Assert.Equal("existentialism", graph.Find("style:existentialism")!.Label);
    }

    /// <summary>Authors with no books or no nationality still appear; blank values are ignored.</summary>
    [Fact]
    public void Build_KeepsLonelyAuthors()
    {
        var library = Sample();
        library.Authors["blank"] = new Author { Name = "Blank", Nationality = "   " };

        var graph = GraphBuilder.Build(library);

        Assert.Empty(graph.NeighborsOf("author:mystery"));
        Assert.Empty(graph.NeighborsOf("author:blank"));
        Assert.Equal(0, graph.Find("author:mystery")!.BookCount);
        Assert.DoesNotContain(
            graph.Nodes,
            n => n.Kind == GraphNodeKind.Nationality && n.Label.Trim().Length == 0
        );
    }

    /// <summary>Book counts: an author's books, books by anyone of a nationality, books carrying a style.</summary>
    [Fact]
    public void Build_CountsBooksPerNode()
    {
        var library = Sample();
        library.Authors["ivan-turgenev"] = new Author
        {
            Name = "Ivan Turgenev",
            Nationality = "Russia",
        };
        library.Books.Add(
            new Book
            {
                Id = "b5",
                Title = "Fathers",
                AuthorId = "ivan-turgenev",
                Styles = ["realism"],
            }
        );

        var graph = GraphBuilder.Build(library);

        Assert.Equal(2, graph.Find("author:fyodor-dostoevsky")!.BookCount);
        Assert.Equal(3, graph.Find("nationality:russia")!.BookCount);
        Assert.Equal(3, graph.Find("style:existentialism")!.BookCount);
        Assert.Equal(2, graph.Find("style:absurdism")!.BookCount);
        Assert.Equal(["b3", "b4"], graph.Find("style:absurdism")!.BookIds.Order());
    }

    /// <summary>Neighbour lookup works in both directions and tolerates unknown ids.</summary>
    [Fact]
    public void Model_LooksUpNeighbors()
    {
        var graph = GraphBuilder.Build(Sample());

        Assert.Equal(
            [
                "nationality:russia",
                "style:existentialism",
                "style:novella",
                "style:philosophical fiction",
            ],
            graph.NeighborsOf("author:fyodor-dostoevsky").Order()
        );
        Assert.Equal(
            ["author:albert-camus", "author:fyodor-dostoevsky"],
            graph.NeighborsOf("style:existentialism").Order()
        );
        Assert.Empty(graph.NeighborsOf("nope"));
        Assert.Null(graph.Find("nope"));
        Assert.Equal(3, graph.NeighborNodes("style:existentialism").Count() + 1);
    }

    /// <summary>A book whose author is missing from the library adds nothing.</summary>
    [Fact]
    public void Build_IgnoresOrphanBooks()
    {
        var library = new Library();
        library.Books.Add(
            new Book
            {
                Id = "b1",
                AuthorId = "ghost",
                Styles = ["lost"],
            }
        );

        var graph = GraphBuilder.Build(library);

        Assert.Empty(graph.Nodes);
        Assert.Empty(graph.Edges);
    }

    /// <summary>An empty library gives an empty graph.</summary>
    [Fact]
    public void Build_EmptyLibrary()
    {
        var graph = GraphBuilder.Build(new Library());

        Assert.Empty(graph.Nodes);
        Assert.Empty(graph.Edges);
    }

    /// <summary>Layout is deterministic for a given seed and differs for another one.</summary>
    [Fact]
    public void Layout_IsDeterministic()
    {
        var graph = GraphBuilder.Build(Sample());

        var a = ForceLayout.Compute(graph, 1100, 640, seed: 7);
        var b = ForceLayout.Compute(graph, 1100, 640, seed: 7);
        var c = ForceLayout.Compute(graph, 1100, 640, seed: 8);

        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
    }

    /// <summary>Every node gets a finite position inside the frame, and no two nodes overlap.</summary>
    [Fact]
    public void Layout_KeepsNodesInsideAndApart()
    {
        var graph = GraphBuilder.Build(Sample());

        var layout = ForceLayout.Compute(graph, 1100, 640);

        Assert.Equal(graph.Nodes.Count, layout.Count);
        foreach (var point in layout.Values)
        {
            Assert.True(double.IsFinite(point.X) && double.IsFinite(point.Y));
            Assert.InRange(point.X, 40, 1060);
            Assert.InRange(point.Y, 40, 600);
        }

        var points = layout.Values.ToList();
        for (var i = 0; i < points.Count; i++)
        for (var j = i + 1; j < points.Count; j++)
        {
            var distance = Math.Sqrt(
                Math.Pow(points[i].X - points[j].X, 2) + Math.Pow(points[i].Y - points[j].Y, 2)
            );
            Assert.True(distance > 20, $"nodes {i} and {j} are only {distance:F1} apart");
        }
    }

    /// <summary>Connected nodes end up closer together than unconnected ones, on average.</summary>
    [Fact]
    public void Layout_PullsConnectedNodesTogether()
    {
        var graph = GraphBuilder.Build(Sample());
        var layout = ForceLayout.Compute(graph, 1100, 640);

        double Distance(string a, string b) =>
            Math.Sqrt(
                Math.Pow(layout[a].X - layout[b].X, 2) + Math.Pow(layout[a].Y - layout[b].Y, 2)
            );

        var connected = graph.Edges.Average(e => Distance(e.From, e.To));
        var edgeKeys = graph.Edges.Select(e => (e.From, e.To)).ToHashSet();
        var unconnected = new List<double>();
        foreach (var a in graph.Nodes)
        foreach (var b in graph.Nodes)
        {
            if (
                string.CompareOrdinal(a.Id, b.Id) < 0
                && !edgeKeys.Contains((a.Id, b.Id))
                && !edgeKeys.Contains((b.Id, a.Id))
            )
                unconnected.Add(Distance(a.Id, b.Id));
        }

        Assert.True(
            connected < unconnected.Average(),
            $"connected {connected:F0} vs unconnected {unconnected.Average():F0}"
        );
    }

    /// <summary>Trivial graphs: nothing, one node (centred) and two disconnected components.</summary>
    [Fact]
    public void Layout_HandlesTrivialAndDisconnectedGraphs()
    {
        Assert.Empty(ForceLayout.Compute(GraphBuilder.Build(new Library()), 800, 600));

        var single = new Library();
        single.Authors["a"] = new Author { Name = "A" };
        var one = ForceLayout.Compute(GraphBuilder.Build(single), 800, 600);
        Assert.Equal(new LayoutPoint(400, 300), one["author:a"]);

        var two = Sample();
        two.Authors["x"] = new Author { Name = "X", Nationality = "Peru" };
        two.Books.Add(
            new Book
            {
                Id = "bx",
                AuthorId = "x",
                Styles = ["magical realism"],
            }
        );
        var layout = ForceLayout.Compute(GraphBuilder.Build(two), 1100, 640);
        Assert.All(layout.Values, p => Assert.InRange(p.X, 40, 1060));
    }

    /// <summary>A few hundred nodes lay out quickly and stay inside the frame.</summary>
    [Fact]
    public void Layout_ScalesToLargeLibraries()
    {
        var library = new Library();
        var random = new Random(3);
        for (var i = 0; i < 250; i++)
        {
            library.Authors[$"a{i}"] = new Author
            {
                Name = $"Author {i}",
                Nationality = $"Country {random.Next(20)}",
            };
            library.Books.Add(
                new Book
                {
                    Id = $"b{i}",
                    AuthorId = $"a{i}",
                    Styles = [$"style {random.Next(30)}", $"style {random.Next(30)}"],
                }
            );
        }

        var graph = GraphBuilder.Build(library);
        var started = DateTime.UtcNow;
        var layout = ForceLayout.Compute(graph, 1100, 640);

        Assert.Equal(graph.Nodes.Count, layout.Count);
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(10));
        Assert.All(layout.Values, p => Assert.InRange(p.Y, 40, 600));
    }
}
