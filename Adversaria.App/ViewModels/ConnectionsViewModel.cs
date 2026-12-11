using Adversaria.Core.Graph;
using Adversaria.Core.Model;
using Adversaria.Core.Storage;
using CommunityToolkit.Mvvm.Input;

namespace Adversaria.App.ViewModels;

/// <summary>A node this book connects to, with a command that opens it in the graph.</summary>
public sealed class ConnectionNodeViewModel : ViewModelBase
{
    /// <summary>Creates the entry. <paramref name="show"/> opens the node in the graph.</summary>
    public ConnectionNodeViewModel(
        GraphNodeKind kind,
        string label,
        string nodeId,
        Action<string> show
    )
    {
        Kind = kind;
        Label = label;
        KindLabel = kind.ToString().ToLowerInvariant();
        OpenCommand = new RelayCommand(() => show(nodeId));
    }

    public GraphNodeKind Kind { get; }
    public string Label { get; }
    public string KindLabel { get; }
    public IRelayCommand OpenCommand { get; }
}

/// <summary>Another book that shares the author or a style with this one.</summary>
public sealed class RelatedBookViewModel : ViewModelBase
{
    /// <summary>Creates the entry. <paramref name="open"/> navigates to that book.</summary>
    public RelatedBookViewModel(Book book, string reason, Action<string> open)
    {
        Title = book.Title;
        Reason = reason;
        OpenCommand = new RelayCommand(() => open(book.Id));
    }

    public string Title { get; }
    public string Reason { get; }
    public IRelayCommand OpenCommand { get; }
}

/// <summary>What the book connects to: its author, nationality, styles and sibling books.</summary>
public sealed class ConnectionsViewModel : ViewModelBase
{
    /// <summary>Derives the connections of one book from the library.</summary>
    public ConnectionsViewModel(Workspace workspace, Book book, INavigator navigator)
    {
        var library = workspace.Library;
        var nodes = new List<ConnectionNodeViewModel>();
        if (library.Authors.TryGetValue(book.AuthorId, out var author))
        {
            nodes.Add(
                new ConnectionNodeViewModel(
                    GraphNodeKind.Author,
                    author.Name,
                    GraphNodeId.Author(book.AuthorId),
                    navigator.ShowGraph
                )
            );
            if (author.Nationality.Length > 0)
            {
                nodes.Add(
                    new ConnectionNodeViewModel(
                        GraphNodeKind.Nationality,
                        author.Nationality,
                        GraphNodeId.Nationality(author.Nationality),
                        navigator.ShowGraph
                    )
                );
            }
        }

        nodes.AddRange(
            book.Styles.Select(style => new ConnectionNodeViewModel(
                GraphNodeKind.Style,
                style,
                GraphNodeId.Style(style),
                navigator.ShowGraph
            ))
        );
        Nodes = nodes;

        var related = new List<RelatedBookViewModel>();
        foreach (var other in library.Books.Where(b => b.Id != book.Id))
        {
            var reasons = new List<string>();
            if (other.AuthorId == book.AuthorId && book.AuthorId.Length > 0)
                reasons.Add("same author");
            var shared = other
                .Styles.Where(s => book.Styles.Contains(s, StringComparer.OrdinalIgnoreCase))
                .ToList();
            if (shared.Count > 0)
                reasons.Add(string.Join(", ", shared));

            if (reasons.Count > 0)
                related.Add(
                    new RelatedBookViewModel(other, string.Join(" · ", reasons), navigator.ShowBook)
                );
        }

        RelatedBooks = related;
    }

    public IReadOnlyList<ConnectionNodeViewModel> Nodes { get; }
    public IReadOnlyList<RelatedBookViewModel> RelatedBooks { get; }
    public bool HasRelatedBooks => RelatedBooks.Count > 0;

    /// <summary>The summary sentence shown on the card under the annotations.</summary>
    public string Summary
    {
        get
        {
            var names = Nodes
                .Where(n => n.Kind != GraphNodeKind.Author)
                .Select(n => n.Label)
                .ToList();
            return names.Count switch
            {
                0 => "no connections yet — add a nationality or style tags",
                1 => names[0],
                _ => string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1],
            };
        }
    }

    public bool HasConnections => Nodes.Any(n => n.Kind != GraphNodeKind.Author);
}
