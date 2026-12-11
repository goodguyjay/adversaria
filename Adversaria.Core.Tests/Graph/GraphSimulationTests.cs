using Adversaria.Core.Graph;
using Adversaria.Core.Model;

namespace Adversaria.Core.Tests.Graph;

public sealed class GraphSimulationTests
{
    /// <summary>A small library with shared nationalities and styles.</summary>
    private static Library Sample()
    {
        var library = new Library();
        library.Authors["a"] = new Author { Name = "A", Nationality = "Russia" };
        library.Authors["b"] = new Author { Name = "B", Nationality = "Russia" };
        library.Authors["c"] = new Author { Name = "C", Nationality = "France" };
        library.Authors["d"] = new Author { Name = "D", Nationality = "Peru" };
        library.Books.Add(
            new Book
            {
                Id = "1",
                AuthorId = "a",
                Styles = ["x", "y"],
            }
        );
        library.Books.Add(
            new Book
            {
                Id = "2",
                AuthorId = "b",
                Styles = ["y"],
            }
        );
        library.Books.Add(
            new Book
            {
                Id = "3",
                AuthorId = "c",
                Styles = ["x"],
            }
        );
        library.Books.Add(
            new Book
            {
                Id = "4",
                AuthorId = "d",
                Styles = ["z"],
            }
        );
        return library;
    }

    /// <summary>Creates a simulation seeded from the static layout.</summary>
    private static GraphSimulation Create(Library? library = null, double spread = 0.2)
    {
        var graph = GraphBuilder.Build(library ?? Sample());
        return new GraphSimulation(graph, ForceLayout.Compute(graph, 1100, 640), 1100, 640, spread);
    }

    /// <summary>Distance between two nodes.</summary>
    private static double Distance(GraphSimulation s, string a, string b)
    {
        var p = s.PositionOf(a);
        var q = s.PositionOf(b);
        return Math.Sqrt(Math.Pow(p.X - q.X, 2) + Math.Pow(p.Y - q.Y, 2));
    }

    /// <summary>The graph starts compressed toward the centre and unfolds as it runs.</summary>
    [Fact]
    public void Run_UnfoldsFromTheCompressedStart()
    {
        var simulation = Create();
        var before = simulation.Bounds()!.Value;

        simulation.RunToRest();
        var after = simulation.Bounds()!.Value;

        Assert.True(after.MaxX - after.MinX > (before.MaxX - before.MinX) * 2);
        Assert.True(simulation.IsSettled);
    }

    /// <summary>It always comes to rest, with finite positions and nodes kept apart.</summary>
    [Fact]
    public void Run_SettlesWithFinitePositionsAndNoOverlap()
    {
        var simulation = Create();

        var steps = simulation.RunToRest();

        Assert.InRange(steps, 20, 1999);
        var ids = simulation.Graph.Nodes.Select(n => n.Id).ToList();
        foreach (var id in ids)
        {
            var p = simulation.PositionOf(id);
            Assert.True(double.IsFinite(p.X) && double.IsFinite(p.Y));
        }

        for (var i = 0; i < ids.Count; i++)
        for (var j = i + 1; j < ids.Count; j++)
            Assert.True(
                Distance(simulation, ids[i], ids[j]) > 25,
                $"{ids[i]} and {ids[j]} overlap"
            );
    }

    /// <summary>Linked nodes end up closer than unlinked ones.</summary>
    [Fact]
    public void Run_PullsLinkedNodesTogether()
    {
        var simulation = Create();
        simulation.RunToRest();
        var graph = simulation.Graph;

        var linked = graph.Edges.Average(e => Distance(simulation, e.From, e.To));
        var edgeKeys = graph.Edges.Select(e => (e.From, e.To)).ToHashSet();
        var others = new List<double>();
        foreach (var a in graph.Nodes)
        foreach (var b in graph.Nodes)
        {
            if (
                string.CompareOrdinal(a.Id, b.Id) < 0
                && !edgeKeys.Contains((a.Id, b.Id))
                && !edgeKeys.Contains((b.Id, a.Id))
            )
                others.Add(Distance(simulation, a.Id, b.Id));
        }

        Assert.True(linked < others.Average());
    }

    /// <summary>The same inputs always give the same positions.</summary>
    [Fact]
    public void Run_IsDeterministic()
    {
        var a = Create();
        var b = Create();

        a.RunToRest();
        b.RunToRest();

        Assert.All(a.Graph.Nodes, n => Assert.Equal(a.PositionOf(n.Id), b.PositionOf(n.Id)));
    }

    /// <summary>A pinned node stays where it was put while the others move around it.</summary>
    [Fact]
    public void Pin_HoldsTheNodeAndMovesTheRest()
    {
        var simulation = Create();
        simulation.RunToRest();
        var neighbour = simulation.Graph.NeighborsOf("author:a")[0];
        var neighbourBefore = simulation.PositionOf(neighbour);

        simulation.Pin("author:a", 1500, 100);
        for (var i = 0; i < 150; i++)
            simulation.Step();

        Assert.True(simulation.IsPinned("author:a"));
        Assert.Equal(new LayoutPoint(1500, 100), simulation.PositionOf("author:a"));
        Assert.NotEqual(neighbourBefore, simulation.PositionOf(neighbour));
        Assert.False(simulation.IsSettled);
    }

    /// <summary>Dragging a node far away drags its neighbours along with it.</summary>
    [Fact]
    public void Pin_DragsLinkedNodesAlong()
    {
        var simulation = Create();
        simulation.RunToRest();
        var neighbour = simulation.Graph.NeighborsOf("author:a")[0];
        var before = Distance(simulation, "author:a", neighbour);

        simulation.Pin(
            "author:a",
            simulation.PositionOf("author:a").X + 600,
            simulation.PositionOf("author:a").Y
        );
        for (var i = 0; i < 300; i++)
            simulation.Step();
        var during = Distance(simulation, "author:a", neighbour);

        Assert.True(
            during < before + 250,
            $"neighbour was left behind: {before:F0} -> {during:F0}"
        );
    }

    /// <summary>Releasing the node lets the simulation cool and settle again.</summary>
    [Fact]
    public void Unpin_LetsTheSimulationSettle()
    {
        var simulation = Create();
        simulation.RunToRest();
        simulation.Pin("author:b", 900, 500);
        for (var i = 0; i < 50; i++)
            simulation.Step();

        simulation.Unpin("author:b");
        var steps = simulation.RunToRest();

        Assert.False(simulation.IsPinned("author:b"));
        Assert.True(simulation.IsSettled);
        Assert.InRange(steps, 1, 1999);
    }

    /// <summary>Reheating wakes a settled graph; a settled graph does not move on its own.</summary>
    [Fact]
    public void Reheat_WakesASettledGraph()
    {
        var simulation = Create();
        simulation.RunToRest();
        var rest = simulation.PositionOf("author:a");
        simulation.Step();
        Assert.Equal(rest, simulation.PositionOf("author:a"));

        simulation.Reheat(0.6);
        simulation.Step();

        Assert.False(simulation.IsSettled);
        Assert.NotEqual(rest, simulation.PositionOf("author:a"));
    }

    /// <summary>Unknown ids and empty graphs are harmless.</summary>
    [Fact]
    public void EdgeCases_AreHarmless()
    {
        var empty = Create(new Library());
        empty.Step();
        Assert.True(empty.IsSettled || empty.Count == 0);
        Assert.Null(empty.Bounds());

        var simulation = Create();
        simulation.Pin("nope", 1, 1);
        simulation.Unpin("nope");
        Assert.Equal(-1, simulation.IndexOf("nope"));
        Assert.False(simulation.IsPinned("nope"));
        Assert.Equal(new LayoutPoint(550, 320), simulation.PositionOf("nope"));
    }
}
