using Adversaria.App.Services;
using Adversaria.Core.Graph;
using Adversaria.Core.Model;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Adversaria.App.ViewModels;

/// <summary>A book listed in the selected-node panel, opening its detail page when clicked.</summary>
public sealed class NodeBookViewModel : ViewModelBase
{
    /// <summary>Creates the link. <paramref name="open"/> navigates to the book.</summary>
    public NodeBookViewModel(Book book, Action<string> open)
    {
        Title = book.Title;
        OpenCommand = new RelayCommand(() => open(book.Id));
    }

    public string Title { get; }
    public IRelayCommand OpenCommand { get; }
}

/// <summary>What the selected-node panel shows for one node.</summary>
public sealed class GraphNodeInfoViewModel : ViewModelBase
{
    private const int MaxBooks = 6;

    /// <summary>Describes a node using the library and the surrounding graph.</summary>
    public GraphNodeInfoViewModel(
        GraphNode node,
        GraphModel graph,
        Library library,
        INavigator navigator
    )
    {
        Kind = node.Kind;
        Title = node.Label;
        KindLabel = node.Kind.ToString().ToLowerInvariant();
        Subtitle = Describe(node, graph, library);
        CountText =
            node.BookCount == 1
                ? "1 book in your library"
                : $"{node.BookCount} books in your library";
        var byId = library.Books.ToDictionary(b => b.Id);
        Books = node
            .BookIds.Where(byId.ContainsKey)
            .Take(MaxBooks)
            .Select(id => new NodeBookViewModel(byId[id], navigator.ShowBook))
            .ToList();
        HiddenBooks = Math.Max(node.BookCount - MaxBooks, 0);
    }

    public GraphNodeKind Kind { get; }
    public string Title { get; }
    public string KindLabel { get; }
    public string Subtitle { get; }
    public string CountText { get; }
    public IReadOnlyList<NodeBookViewModel> Books { get; }
    public int HiddenBooks { get; }
    public bool HasSubtitle => Subtitle.Length > 0;
    public bool HasHiddenBooks => HiddenBooks > 0;
    public string HiddenBooksText => $"and {HiddenBooks} more";

    /// <summary>Authors: "Nationality · styles". nationalities and styles: the authors they connect.</summary>
    private static string Describe(GraphNode node, GraphModel graph, Library library)
    {
        var neighbors = graph.NeighborNodes(node.Id).ToList();
        if (node.Kind == GraphNodeKind.Author)
        {
            var nationality = neighbors
                .Where(n => n.Kind == GraphNodeKind.Nationality)
                .Select(n => n.Label);
            var styles = neighbors
                .Where(n => n.Kind == GraphNodeKind.Style)
                .Select(n => n.Label)
                .Order();
            var styleText = string.Join(", ", styles);
            return string.Join(" · ", nationality.Append(styleText).Where(s => s.Length > 0));
        }

        var authors = neighbors
            .Where(n => n.Kind == GraphNodeKind.Author)
            .Select(n => n.Label)
            .Order()
            .ToList();
        var shown = string.Join(", ", authors.Take(4));
        return authors.Count > 4 ? $"{shown} and {authors.Count - 4} more" : shown;
    }
}

/// <summary>The connections graph page: derived from the library, laid out, searchable and selectable.</summary>
public sealed partial class GraphViewModel : ViewModelBase
{
    public const double LayoutWidth = 1100;
    public const double LayoutHeight = 640;

    private readonly WorkspaceService _workspaces;
    private readonly INavigator _navigator;

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    public partial GraphNodeInfoViewModel? Selected { get; private set; }

    [ObservableProperty]
    public partial string? SelectedId { get; set; }

    [ObservableProperty]
    public partial IReadOnlySet<string>? MatchIds { get; set; }

    /// <summary>Builds the graph for the open workspace. <paramref name="nodeId"/> preselects a node.</summary>
    public GraphViewModel(WorkspaceService workspaces, INavigator navigator, string? nodeId)
    {
        _workspaces = workspaces;
        _navigator = navigator;
        var library = workspaces.Current?.Library ?? new Library();
        Graph = GraphBuilder.Build(library);
        Layout = ForceLayout.Compute(Graph, LayoutWidth, LayoutHeight);
        Simulation = new GraphSimulation(Graph, Layout, LayoutWidth, LayoutHeight);
        if (nodeId is not null && Graph.Find(nodeId) is not null)
            Select(nodeId);
    }

    public GraphModel Graph { get; }
    public IReadOnlyDictionary<string, LayoutPoint> Layout { get; }

    /// <summary>The live physics of the graph, started from <see cref="Layout"/> and driven by the canvas.</summary>
    public GraphSimulation Simulation { get; }
    public bool IsEmpty => Graph.Nodes.Count == 0;
    public bool HasSelection => Selected is not null;
    public int NodeCount => Graph.Nodes.Count;

    /// <summary>Raised when the view should centre on a node (after a search or a preselection).</summary>
    public event EventHandler<string>? CenterRequested;

    /// <summary>Selects a node (or clears the selection with null) and fills the side panel.</summary>
    public void Select(string? id)
    {
        if (id is null || Graph.Find(id) is not { } node)
        {
            SelectedId = null;
            Selected = null;
            return;
        }

        SelectedId = id;
        Selected = new GraphNodeInfoViewModel(
            node,
            Graph,
            _workspaces.Current?.Library ?? new Library(),
            _navigator
        );
    }

    /// <summary>Selects the first search match and asks the view to center on it.</summary>
    [RelayCommand]
    private void JumpToMatch()
    {
        var first = Graph.Nodes.FirstOrDefault(n => MatchIds?.Contains(n.Id) == true);
        if (first is null)
            return;

        Select(first.Id);
        CenterRequested?.Invoke(this, first.Id);
    }

    /// <summary>Clears the selection.</summary>
    [RelayCommand]
    private void ClearSelection() => Select(null);

    /// <summary>Asks the view to center on the preselected node once it is shown.</summary>
    public void RequestInitialCenter()
    {
        if (SelectedId is { } id)
            CenterRequested?.Invoke(this, id);
    }

    /// <summary>Recomputes which nodes match the search text (empty text means no highlighting).</summary>
    partial void OnSearchTextChanged(string value)
    {
        var text = value.Trim();
        MatchIds =
            text.Length == 0
                ? null
                : Graph
                    .Nodes.Where(n =>
                        n.Label.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                    )
                    .Select(n => n.Id)
                    .ToHashSet();
    }
}
