namespace Adversaria.Core.Model;

/// <summary>The contents of <c>library.json</c>: authors keyed by slug id, and books.</summary>
public sealed class Library
{
    public Dictionary<string, Author> Authors { get; set; } = new();
    public List<Book> Books { get; set; } = [];
}
