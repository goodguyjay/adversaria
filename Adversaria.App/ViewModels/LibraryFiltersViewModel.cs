using System.Collections.ObjectModel;
using Adversaria.Core.Model;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Adversaria.App.ViewModels;

/// <summary>The sidebar block of the library page: search, genre and status chips.</summary>
public sealed partial class LibraryFiltersViewModel : ViewModelBase
{
    private readonly Action _changed;

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    /// <summary>Creates the filters; <paramref name="changed"/> runs after any filter edit.</summary>
    public LibraryFiltersViewModel(Action changed)
    {
        _changed = changed;
        StatusChips =
        [
            .. Enum.GetValues<ReadingStatus>()
                .Select(s => new FilterChipViewModel(s.ToString().ToLowerInvariant(), changed)),
        ];
    }

    public ObservableCollection<FilterChipViewModel> GenreChips { get; } = [];
    public ObservableCollection<FilterChipViewModel> StatusChips { get; }
    public bool HasGenres => GenreChips.Count > 0;

    /// <summary>Whether any search text or chip is active.</summary>
    public bool IsFiltering =>
        SearchText.Trim().Length > 0
        || GenreChips.Any(c => c.IsActive)
        || StatusChips.Any(c => c.IsActive);

    /// <summary>
    /// Replaces the genre chips with the given styles, keeping the selection of chips that still
    /// exist so a refresh never silently drops the user's filters.
    /// </summary>
    public void SetGenres(IEnumerable<string> styles)
    {
        var active = GenreChips.Where(c => c.IsActive).Select(c => c.Label).ToHashSet();
        GenreChips.Clear();
        foreach (
            var style in styles
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase)
        )
        {
            GenreChips.Add(new FilterChipViewModel(style, _changed, active.Contains(style)));
        }

        OnPropertyChanged(nameof(HasGenres));
    }

    /// <summary>
    /// Returns whether a book passes every filter: the search text must appear in the title or
    /// author name, and the book must match one of the active genres and one of the active statuses.
    /// </summary>
    public bool Matches(Book book, string authorName)
    {
        var search = SearchText.Trim();
        if (
            search.Length > 0
            && !book.Title.Contains(search, StringComparison.CurrentCultureIgnoreCase)
            && !authorName.Contains(search, StringComparison.CurrentCultureIgnoreCase)
        )
        {
            return false;
        }

        var genres = GenreChips.Where(c => c.IsActive).Select(c => c.Label).ToList();
        if (
            genres.Count > 0
            && !book.Styles.Any(s => genres.Contains(s, StringComparer.OrdinalIgnoreCase))
        )
        {
            return false;
        }

        var statuses = StatusChips.Where(c => c.IsActive).Select(c => c.Label).ToList();
        return statuses.Count == 0 || statuses.Contains(book.Status.ToString().ToLowerInvariant());
    }

    /// <summary>Reacts to typing in the search box.</summary>
    partial void OnSearchTextChanged(string value) => _changed();
}
