using System.Collections.ObjectModel;
using Adversaria.App.Services;
using Adversaria.Core.Catalog;
using Adversaria.Core.Covers;
using Adversaria.Core.Model;
using Adversaria.Core.Storage;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Adversaria.App.ViewModels;

/// <summary>The two steps of the add-book flow.</summary>
public enum AddStep
{
    Search,
    Form,
}

/// <summary>One search result card, its thumbnail loads in the background.</summary>
public sealed partial class SearchResultViewModel : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasThumbnail))]
    public partial Bitmap? Thumbnail { get; set; }

    /// <summary>Wraps a result; <paramref name="pick"/> runs when the card is clicked.</summary>
    public SearchResultViewModel(BookSearchResult result, Action<SearchResultViewModel> pick)
    {
        Result = result;
        Fallback = CoverPalette.BrushFor(result.Title);
        PickCommand = new RelayCommand(() => pick(this));
    }

    public BookSearchResult Result { get; }
    public IBrush Fallback { get; }
    public IRelayCommand PickCommand { get; }

    /// <summary>The downloaded cover, once available, so choosing the result needs no second download.</summary>
    public byte[]? Webp { get; set; }

    public bool HasThumbnail => Thumbnail is not null;
    public string Title => Result.Title;

    /// <summary>"Author · year", leaving out whatever is unknown.</summary>
    public string AuthorLine =>
        string.Join(
            " · ",
            new[] { Result.Author, Result.Year?.ToString() ?? "" }.Where(s => s.Length > 0)
        );

    public string Edition => Result.Edition;
    public bool HasEdition => Edition.Length > 0;
    public string Sources => string.Join(" + ", Result.Sources).ToLowerInvariant();
}

/// <summary>A removable style tag chip on the form.</summary>
public sealed class StyleTagViewModel : ViewModelBase
{
    /// <summary>Creates the chip. <paramref name="remove"/> deletes it from the form.</summary>
    public StyleTagViewModel(string label, Action<StyleTagViewModel> remove)
    {
        Label = label;
        RemoveCommand = new RelayCommand(() => remove(this));
    }

    public string Label { get; }
    public IRelayCommand RemoveCommand { get; }
}

/// <summary>
/// Add a book: search the catalogs (ISBN preferred), pick an edition, then review and edit the
/// prefilled form before it is written to the workspace. Manual entry is always available.
/// </summary>
public sealed partial class AddBookViewModel : ViewModelBase
{
    private const int FormCoverWidth = 320;

    private readonly WorkspaceService _workspaces;
    private readonly INavigator _navigator;
    private readonly CatalogServices _catalog;
    private CancellationTokenSource? _searchCancellation;
    private CancellationTokenSource? _coverCancellation;
    private bool _nationalityEdited;
    private bool _settingNationality;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSearchStep))]
    [NotifyPropertyChangedFor(nameof(IsFormStep))]
    public partial AddStep Step { get; set; } = AddStep.Search;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchCommand))]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchCommand))]
    public partial bool IsSearching { get; set; }

    [ObservableProperty]
    public partial string ResultsHeader { get; set; } = "";

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = "";

    [ObservableProperty]
    public partial string Title { get; set; } = "";

    [ObservableProperty]
    public partial string Author { get; set; } = "";

    [ObservableProperty]
    public partial string Nationality { get; set; } = "";

    [ObservableProperty]
    public partial string OriginalLanguage { get; set; } = "";

    [ObservableProperty]
    public partial string Edition { get; set; } = "";

    [ObservableProperty]
    public partial string StyleInput { get; set; } = "";

    [ObservableProperty]
    public partial string StartedInput { get; set; } = "";

    [ObservableProperty]
    public partial string FinishedInput { get; set; } = "";

    [ObservableProperty]
    public partial string AbandonedReason { get; set; } = "";

    [ObservableProperty]
    public partial string Error { get; set; } = "";

    [ObservableProperty]
    public partial ReadingStatus Status { get; set; } = ReadingStatus.Planned;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCover))]
    [NotifyPropertyChangedFor(nameof(NoCover))]
    [NotifyPropertyChangedFor(nameof(CoverButtonLabel))]
    public partial Bitmap? CoverBitmap { get; set; }

    [ObservableProperty]
    public partial bool IsFetchingCover { get; set; }

    /// <summary>Creates the flow with the shell's navigator and the online lookups.</summary>
    public AddBookViewModel(
        WorkspaceService workspaces,
        INavigator navigator,
        IFileDialogService dialogs,
        CatalogServices catalog
    )
    {
        _workspaces = workspaces;
        _navigator = navigator;
        _catalog = catalog;
        StatusChoices =
        [
            .. Enum.GetValues<ReadingStatus>()
                .Select(s => new StatusChoiceViewModel(s, PickStatus, s == ReadingStatus.Planned)),
        ];
        CoverPicker = new CoverPickerViewModel(
            catalog,
            dialogs,
            () => $"{Title} {Author}".Trim() is { Length: > 0 } text ? text : SearchText,
            SetCover
        );
    }

    public ObservableCollection<SearchResultViewModel> Results { get; } = [];
    public ObservableCollection<StyleTagViewModel> Styles { get; } = [];
    public IReadOnlyList<StatusChoiceViewModel> StatusChoices { get; }
    public CoverPickerViewModel CoverPicker { get; }

    /// <summary>Completes when the background result thumbnails have finished loading.</summary>
    public Task ThumbnailsTask { get; private set; } = Task.CompletedTask;

    /// <summary>Completes when the background cover download of the picked result has finished.</summary>
    public Task CoverTask { get; private set; } = Task.CompletedTask;

    public bool IsSearchStep => Step == AddStep.Search;
    public bool IsFormStep => Step == AddStep.Form;
    public bool HasResults => Results.Count > 0;
    public bool HasCover => CoverBitmap is not null;
    public bool NoCover => CoverBitmap is null;
    public string CoverButtonLabel => HasCover ? "replace cover" : "upload cover";
    public bool ShowStarted => BookStatusRules.ShowsStarted(Status);
    public bool ShowFinished => BookStatusRules.ShowsFinished(Status);
    public bool ShowReason => BookStatusRules.ShowsReason(Status);
    public bool HasError => Error.Length > 0;

    /// <summary>The cover that will be saved with the book, as WebP bytes (null for none).</summary>
    public byte[]? CoverWebp { get; private set; }

    /// <summary>Searches the catalogs, an ISBN in the box is looked up directly.</summary>
    [RelayCommand(CanExecute = nameof(CanSearch))]
    private async Task SearchAsync()
    {
        _searchCancellation?.Cancel();
        var cancellation = _searchCancellation = new CancellationTokenSource();
        var token = cancellation.Token;
        var query = SearchText.Trim();

        IsSearching = true;
        StatusMessage = "searching…";
        ResultsHeader = "";
        Results.Clear();
        OnPropertyChanged(nameof(HasResults));
        try
        {
            var outcome = await _catalog.Search.SearchAsync(query, token);
            if (token.IsCancellationRequested)
                return;

            foreach (var result in outcome.Results)
                Results.Add(new SearchResultViewModel(result, PickResult));

            OnPropertyChanged(nameof(HasResults));
            ResultsHeader = Results.Count > 0 ? $"results for “{query}”" : "";
            StatusMessage = ComposeStatus(outcome);
            ThumbnailsTask = LoadThumbnailsAsync([.. Results], token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            if (ReferenceEquals(_searchCancellation, cancellation))
                IsSearching = false;
        }
    }

    /// <summary>Skips the lookup and shows an empty form.</summary>
    [RelayCommand]
    private void ManualEntry() => OpenForm(null);

    /// <summary>Returns to the search step, keeping the results.</summary>
    [RelayCommand]
    private void BackToSearch()
    {
        _coverCancellation?.Cancel();
        CoverPicker.CloseCommand.Execute(null);
        Step = AddStep.Search;
    }

    /// <summary>Abandons the flow and returns to the library.</summary>
    [RelayCommand]
    private void Cancel() => _navigator.ShowLibrary();

    /// <summary>Adds the typed text (comma separated) to the style tags.</summary>
    [RelayCommand]
    private void AddStyle()
    {
        foreach (var part in StyleInput.Split(','))
            AddStyleTag(part);

        StyleInput = "";
    }

    /// <summary>Validates the form, writes the book (and author, cover) and opens its page.</summary>
    [RelayCommand]
    private void Save()
    {
        Error = "";
        if (_workspaces.Current is not { } workspace)
            return;

        var title = Title.Trim();
        var authorName = Author.Trim();
        if (title.Length == 0)
        {
            Error = "a title is required.";
            return;
        }

        if (authorName.Length == 0)
        {
            Error = "an author is required.";
            return;
        }

        string? started = null;
        string? finished = null;
        if (
            (ShowStarted && !MonthYear.TryParse(StartedInput, out started))
            || (ShowFinished && !MonthYear.TryParse(FinishedInput, out finished))
        )
        {
            Error = "use a month and year for the dates, like Feb 2026.";
            return;
        }

        var authorId = Slug.From(authorName);
        if (!workspace.Library.Authors.TryGetValue(authorId, out var author))
        {
            author = new Author { Name = authorName };
            workspace.Library.Authors[authorId] = author;
        }

        if (Nationality.Trim().Length > 0)
            author.Nationality = Nationality.Trim();

        var book = new Book
        {
            Id = Ids.NewBookId(),
            Title = title,
            AuthorId = authorId,
            OriginalLanguage = OriginalLanguage.Trim(),
            Edition = Edition.Trim(),
            Styles = Styles.Select(s => s.Label).ToList(),
            Status = Status,
            StartedAt = started,
            FinishedAt = finished,
            AbandonedReason = AbandonedReason.Trim().Length == 0 ? null : AbandonedReason.Trim(),
        };
        BookStatusRules.Apply(book, Status);
        workspace.Library.Books.Add(book);
        if (CoverWebp is not null)
            workspace.SetCover(book.Id, CoverWebp);

        _workspaces.RequestSave();
        _navigator.ShowBook(book.Id);
    }

    /// <summary>Whether there is text to search for and no search is running.</summary>
    private bool CanSearch() => SearchText.Trim().Length > 0 && !IsSearching;

    /// <summary>Builds the line under the results from the warnings and result count.</summary>
    private static string ComposeStatus(BookSearchOutcome outcome)
    {
        var parts = new List<string>();
        if (outcome.Results.Count == 0)
            parts.Add("no results. try an ISBN, or enter the details manually.");
        parts.AddRange(outcome.Warnings);
        return string.Join("  ·  ", parts);
    }

    /// <summary>Prefills the form from a chosen result and starts fetching its cover.</summary>
    private void PickResult(SearchResultViewModel card) => OpenForm(card);

    /// <summary>Resets the form (from a result, or blank for manual entry) and shows it.</summary>
    private void OpenForm(SearchResultViewModel? card)
    {
        _coverCancellation?.Cancel();
        var result = card?.Result;
        _nationalityEdited = false;

        Title = result?.Title ?? "";
        Author = result?.Author ?? "";
        OriginalLanguage = result?.OriginalLanguage ?? "";
        Edition = result?.Edition ?? "";
        StyleInput = "";
        Styles.Clear();
        foreach (var style in result?.Styles ?? [])
            AddStyleTag(style);

        StartedInput = "";
        FinishedInput = "";
        AbandonedReason = "";
        Error = "";
        PickStatus(ReadingStatus.Planned);
        SetNationalityFromLibrary();
        ClearCover();
        Step = AddStep.Form;

        if (card?.Webp is { } preloaded)
            SetCover(preloaded);
        else if (result is { CoverUrls.Count: > 0 })
            CoverTask = FetchCoverAsync(result.CoverUrls);
    }

    /// <summary>Downloads the first working cover URL and uses it, unless the user picked another meanwhile.</summary>
    private async Task FetchCoverAsync(IReadOnlyList<string> urls)
    {
        var cancellation = _coverCancellation = new CancellationTokenSource();
        var token = cancellation.Token;
        IsFetchingCover = true;
        try
        {
            foreach (var url in urls)
            {
                try
                {
                    var webp = await _catalog.Covers.FetchWebpAsync(url, token);
                    if (!token.IsCancellationRequested)
                        SetCover(webp);
                    return;
                }
                catch (CoverException) { }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            if (ReferenceEquals(_coverCancellation, cancellation))
                IsFetchingCover = false;
        }
    }

    /// <summary>Uses the given WebP bytes as the cover to save.</summary>
    private void SetCover(byte[] webp)
    {
        _coverCancellation?.Cancel();
        CoverWebp = webp;
        try
        {
            using var stream = new MemoryStream(webp);
            CoverBitmap = Bitmap.DecodeToWidth(stream, FormCoverWidth);
        }
        catch (Exception ex)
            when (ex is InvalidOperationException or ArgumentException or NullReferenceException)
        {
            CoverBitmap = null;
        }
    }

    /// <summary>Removes any chosen cover.</summary>
    private void ClearCover()
    {
        CoverWebp = null;
        CoverBitmap = null;
        IsFetchingCover = false;
    }

    /// <summary>Adds one tag, ignoring blanks and duplicates (case-insensitive).</summary>
    private void AddStyleTag(string text)
    {
        var tag = text.Trim().ToLowerInvariant();
        if (tag.Length == 0 || Styles.Any(s => s.Label == tag))
            return;

        Styles.Add(new StyleTagViewModel(tag, s => Styles.Remove(s)));
    }

    /// <summary>Switches the status chips and the fields they reveal.</summary>
    private void PickStatus(ReadingStatus status)
    {
        Status = status;
        foreach (var choice in StatusChoices)
            choice.IsActive = choice.Status == status;

        OnPropertyChanged(nameof(ShowStarted));
        OnPropertyChanged(nameof(ShowFinished));
        OnPropertyChanged(nameof(ShowReason));
    }

    /// <summary>Fetches each result's cover in the background so the cards fill in as they arrive.</summary>
    private async Task LoadThumbnailsAsync(
        IReadOnlyList<SearchResultViewModel> cards,
        CancellationToken cancellation
    )
    {
        await Task.WhenAll(
            cards.Select(async card =>
            {
                if (card.Result.CoverUrls.Count == 0)
                    return;

                try
                {
                    var webp = await _catalog.Covers.FetchWebpAsync(
                        card.Result.CoverUrls[0],
                        cancellation
                    );
                    if (cancellation.IsCancellationRequested)
                        return;

                    card.Webp = webp;
                    using var stream = new MemoryStream(webp);
                    card.Thumbnail = Bitmap.DecodeToWidth(stream, 120);
                }
                catch (Exception ex)
                    when (ex
                            is CoverException
                                or OperationCanceledException
                                or InvalidOperationException
                                or ArgumentException
                                or NullReferenceException
                    ) { }
            })
        );
    }

    /// <summary>Prefills the nationality from the library when the typed author is already known.</summary>
    private void SetNationalityFromLibrary()
    {
        if (_nationalityEdited || _workspaces.Current is not { } workspace)
            return;

        var known =
            Author.Trim().Length > 0
            && workspace.Library.Authors.TryGetValue(Slug.From(Author), out var author)
                ? author.Nationality
                : "";
        _settingNationality = true;
        Nationality = known;
        _settingNationality = false;
    }

    /// <summary>Re-evaluates the author's known nationality as the name is typed.</summary>
    partial void OnAuthorChanged(string value) => SetNationalityFromLibrary();

    /// <summary>Remembers that the user typed a nationality so it isn't overwritten.</summary>
    partial void OnNationalityChanged(string value)
    {
        if (!_settingNationality)
            _nationalityEdited = true;
    }

    /// <summary>Updates which status-dependent fields are shown.</summary>
    partial void OnStatusChanged(ReadingStatus value)
    {
        OnPropertyChanged(nameof(ShowStarted));
        OnPropertyChanged(nameof(ShowFinished));
        OnPropertyChanged(nameof(ShowReason));
    }

    /// <summary>Raises the derived error-visibility property.</summary>
    partial void OnErrorChanged(string value) => OnPropertyChanged(nameof(HasError));
}
