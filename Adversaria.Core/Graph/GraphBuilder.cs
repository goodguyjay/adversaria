using Adversaria.Core.Model;

namespace Adversaria.Core.Graph;

/// <summary>
/// Derives the connections graph from a library, per FORMAT.md: an author node per author, a
/// nationality node per distinct nationality, a style node per distinct style on any book; edges
/// from each author to their nationality and to every style on that author's books.
/// </summary>
public static class GraphBuilder
{
    /// <summary>Builds the graph; nodes are ordered authors, nationalities, styles, each alphabetically.</summary>
    public static GraphModel Build(Library library)
    {
        var booksByAuthor = library
            .Books.GroupBy(b => b.AuthorId)
            .ToDictionary(g => g.Key, g => g.ToList());

        // The label of a merged node is the casing the user typed first (library order).
        var styleLabels = new Dictionary<string, string>();
        foreach (
            var style in library
                .Books.SelectMany(b => b.Styles)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
        )
            styleLabels.TryAdd(GraphNodeId.Style(style), style);

        var nationalityLabels = new Dictionary<string, string>();
        foreach (
            var nationality in library
                .Authors.Values.Select(a => a.Nationality.Trim())
                .Where(n => n.Length > 0)
        )
            nationalityLabels.TryAdd(GraphNodeId.Nationality(nationality), nationality);

        var authorNodes = new List<GraphNode>();
        var nationalities = new Dictionary<string, (string Label, List<string> Books)>();
        var styles = new Dictionary<string, (string Label, List<string> Books)>();
        var edges = new HashSet<GraphEdge>();

        foreach (
            var (authorId, author) in library.Authors.OrderBy(
                a => a.Value.Name,
                StringComparer.CurrentCultureIgnoreCase
            )
        )
        {
            var books = booksByAuthor.GetValueOrDefault(authorId) ?? [];
            var authorNodeId = GraphNodeId.Author(authorId);
            authorNodes.Add(
                new GraphNode(
                    authorNodeId,
                    GraphNodeKind.Author,
                    author.Name,
                    books.Select(b => b.Id).ToList()
                )
            );

            var nationality = author.Nationality.Trim();
            if (nationality.Length > 0)
            {
                var id = GraphNodeId.Nationality(nationality);
                if (!nationalities.TryGetValue(id, out var entry))
                    nationalities[id] = entry = (nationalityLabels[id], []);

                entry.Books.AddRange(books.Select(b => b.Id));
                edges.Add(new GraphEdge(authorNodeId, id));
            }

            foreach (var book in books)
            {
                foreach (var style in book.Styles.Select(s => s.Trim()).Where(s => s.Length > 0))
                {
                    var id = GraphNodeId.Style(style);
                    if (!styles.TryGetValue(id, out var entry))
                        styles[id] = entry = (styleLabels[id], []);

                    if (!entry.Books.Contains(book.Id))
                        entry.Books.Add(book.Id);
                    edges.Add(new GraphEdge(authorNodeId, id));
                }
            }
        }

        var nodes = new List<GraphNode>(authorNodes);
        nodes.AddRange(
            nationalities
                .OrderBy(n => n.Value.Label, StringComparer.CurrentCultureIgnoreCase)
                .Select(n => new GraphNode(
                    n.Key,
                    GraphNodeKind.Nationality,
                    n.Value.Label,
                    n.Value.Books
                ))
        );
        nodes.AddRange(
            styles
                .OrderBy(s => s.Value.Label, StringComparer.CurrentCultureIgnoreCase)
                .Select(s => new GraphNode(
                    s.Key,
                    GraphNodeKind.Style,
                    s.Value.Label,
                    s.Value.Books
                ))
        );

        return new GraphModel(nodes, edges.ToList());
    }
}
