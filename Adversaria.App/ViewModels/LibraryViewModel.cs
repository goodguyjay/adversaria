using System.Collections.ObjectModel;
using Adversaria.App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Adversaria.App.ViewModels;

/// <summary>The library grid page with its sidebar filters.</summary>
public sealed partial class LibraryViewModel : ViewModelBase, ISidebarExtrasProvider
{
    private readonly WorkspaceService _workspaces;
    private readonly INavigator _navigator;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    [NotifyPropertyChangedFor(nameof(HasNoMatches))]
    public partial bool HasBooks { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoMatches))]
    public partial int VisibleCount { get; set; }

    /// <summary>Creates the page for the open workspace and loads its books.</summary>
    public LibraryViewModel(WorkspaceService workspaces, INavigator navigator)
    {
        _workspaces = workspaces;
        _navigator = navigator;
        Filters = new LibraryFiltersViewModel(ApplyFilters);
        Refresh();
    }

    public LibraryFiltersViewModel Filters { get; }
    public ObservableCollection<BookCardViewModel> Books { get; } = [];

    public object SidebarExtras => Filters;

    /// <summary>True when the workspace has no books at all.</summary>
    public bool IsEmpty => !HasBooks;

    /// <summary>True when there are books but the current filters hide all of them.</summary>
    public bool HasNoMatches => HasBooks && VisibleCount == 0;

    /// <summary>Rebuilds the tiles and genre chips from the workspace, keeping the active filters.</summary>
    public void Refresh()
    {
        if (_workspaces.Current is not { } workspace)
            return;

        _all =
        [
            .. workspace.Library.Books.Select(b => new BookCardViewModel(workspace, b, _navigator)),
        ];
        HasBooks = _all.Count > 0;
        Filters.SetGenres(workspace.Library.Books.SelectMany(b => b.Styles));
        ApplyFilters();
    }

    private List<BookCardViewModel> _all = [];

    /// <summary>Shows only the tiles that pass the current filters, in library order.</summary>
    private void ApplyFilters()
    {
        Books.Clear();
        foreach (var card in _all.Where(c => Filters.Matches(c.Book, c.AuthorName)))
            Books.Add(card);

        VisibleCount = Books.Count;
    }

    /// <summary>Starts the add-book flow.</summary>
    [RelayCommand]
    private void AddBook() => _navigator.ShowAddBook();
}
