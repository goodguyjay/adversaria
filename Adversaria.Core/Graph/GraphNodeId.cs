namespace Adversaria.Core.Graph;

/// <summary>The three kinds of node in the connections graph.</summary>
public enum GraphNodeKind
{
    Author,
    Nationality,
    Style,
}

/// <summary>
/// Builds the stable string ids used to refer to graph nodes (e.g. <c>style:absurdism</c>).
/// Nationality and style ids are case-insensitive so "Existentialism" and "existentialism" are one node.
/// </summary>
public static class GraphNodeId
{
    /// <summary>Id of the node for an author slug.</summary>
    public static string Author(string authorId) => "author:" + authorId;

    /// <summary>Id of the node for a nationality value.</summary>
    public static string Nationality(string nationality) =>
        "nationality:" + nationality.Trim().ToLowerInvariant();

    /// <summary>Id of the node for a style tag.</summary>
    public static string Style(string style) => "style:" + style.Trim().ToLowerInvariant();
}
