namespace Adversaria.Core.Graph;

/// <summary>One node of the connections graph, with the facts the selection panel shows.</summary>
/// <param name="Id">Stable id, see <see cref="GraphNodeId"/>.</param>
/// <param name="Kind">Author, nationality or style.</param>
/// <param name="Label">Display text.</param>
/// <param name="BookIds">The books this node stands for (an author's books, or every book under it).</param>
public sealed record GraphNode(
    string Id,
    GraphNodeKind Kind,
    string Label,
    IReadOnlyList<string> BookIds
)
{
    public int BookCount => BookIds.Count;
}

/// <summary>An undirected connection between two nodes.</summary>
public sealed record GraphEdge(string From, string To);

/// <summary>The derived graph: nodes, edges and neighbour lookup. Never persisted.</summary>
public sealed class GraphModel
{
    private readonly Dictionary<string, GraphNode> _nodesById;
    private readonly Dictionary<string, List<string>> _neighbors;

    /// <summary>Indexes the nodes and edges for lookup.</summary>
    public GraphModel(IReadOnlyList<GraphNode> nodes, IReadOnlyList<GraphEdge> edges)
    {
        Nodes = nodes;
        Edges = edges;
        _nodesById = nodes.ToDictionary(n => n.Id);
        _neighbors = nodes.ToDictionary(n => n.Id, _ => new List<string>());
        foreach (var edge in edges)
        {
            _neighbors[edge.From].Add(edge.To);
            _neighbors[edge.To].Add(edge.From);
        }
    }

    public IReadOnlyList<GraphNode> Nodes { get; }
    public IReadOnlyList<GraphEdge> Edges { get; }

    /// <summary>Returns the node with the given id, or null.</summary>
    public GraphNode? Find(string id) => _nodesById.GetValueOrDefault(id);

    /// <summary>Returns the ids of the nodes directly connected to a node (empty for unknown ids).</summary>
    public IReadOnlyList<string> NeighborsOf(string id) =>
        _neighbors.TryGetValue(id, out var list) ? list : [];

    /// <summary>Returns the neighbours of a node as nodes.</summary>
    public IEnumerable<GraphNode> NeighborNodes(string id) =>
        NeighborsOf(id).Select(n => _nodesById[n]);
}
