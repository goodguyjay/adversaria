using Adversaria.App.Services;
using Adversaria.Core.Graph;
using Adversaria.Core.Model;
using Adversaria.Core.Storage;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Adversaria.App.ViewModels;

/// <summary>The tabs of the book detail page.</summary>
public enum DetailTab
{
    Annotations,
    Connections,
}

/// <summary>One reading-status pill in the status selector.</summary>
public sealed partial class StatusChoiceViewModel : ViewModelBase
{
    [ObservableProperty]
    private bool _isActive;

    /// <summary>Creates a pill for a status; <paramref name="pick"/> runs when it is clicked.</summary>
    public StatusChoiceViewModel(ReadingStatus status, Action<ReadingStatus> pick, bool isActive)
    {
        Status = status;
        Label = status.ToString().ToLowerInvariant();
        _isActive = isActive;
        PickCommand = new RelayCommand(() => pick(status));
    }

    public ReadingStatus Status { get; }
    public string Label { get; }
    public IRelayCommand PickCommand { get; }
}

/// <summary>The detail page of one book: metadata, reading status, annotations and connections.</summary>
public sealed partial class BookDetailViewModel : ViewModelBase
{
    private readonly WorkspaceService _workspaces;
    private readonly INavigator _navigator;
    private readonly Workspace _workspace;
    private readonly Book? _book;

    // Values cleared by a status switch, offered back if the user returns to a status that uses them.
    private string? _stashedStarted;
    private string? _stashedFinished;
    private string? _stashedReason;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnnotationsTab))]
    [NotifyPropertyChangedFor(nameof(IsConnectionsTab))]
    public partial DetailTab SelectedTab { get; set; } = DetailTab.Annotations;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowDatesDisplay))]
    [NotifyPropertyChangedFor(nameof(ShowDatesEditor))]
    public partial bool IsEditingDates { get; set; }

    [ObservableProperty]
    public partial string StartedInput { get; set; } = "";

    [ObservableProperty]
    public partial string FinishedInput { get; set; } = "";

    [ObservableProperty]
    public partial string DatesError { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowRatingDisplay))]
    public partial bool IsEditingRating { get; set; }

    [ObservableProperty]
    public partial string RatingInput { get; set; } = "";

    [ObservableProperty]
    public partial string RatingError { get; set; } = "";

    [ObservableProperty]
    public partial Bitmap? Cover { get; set; }

    [ObservableProperty]
    public partial bool IsConfirmingDelete { get; set; }

    /// <summary>Opens the page for the given book id; <see cref="IsFound"/> is false for unknown ids.</summary>
    public BookDetailViewModel(
        WorkspaceService workspaces,
        INavigator navigator,
        IFileDialogService dialogs,
        CatalogServices catalog,
        string bookId,
        TimeProvider? time = null
    )
    {
        _workspaces = workspaces;
        _navigator = navigator;
        Dialogs = dialogs;
        _workspace =
            workspaces.Current ?? throw new InvalidOperationException("No workspace is open.");
        _book = _workspace.Library.Books.FirstOrDefault(b => b.Id == bookId);
        StatusChoices =
        [
            .. Enum.GetValues<ReadingStatus>()
                .Select(s => new StatusChoiceViewModel(s, PickStatus, _book?.Status == s)),
        ];
        if (_book is null)
            return;

        Cover = CoverImages.Load(_workspace, _book.Id, DetailCoverWidth);
        CoverFallback = CoverPalette.BrushFor(_book.Title);
        Connections = new ConnectionsViewModel(_workspace, _book, navigator);
        CoverPicker = new CoverPickerViewModel(
            catalog,
            dialogs,
            () => $"{Title} {AuthorName}".Trim(),
            ReplaceCover
        );
        Annotations = new AnnotationsViewModel(_workspaces, _book, time);
    }

    private const int DetailCoverWidth = 480;

    public IFileDialogService Dialogs { get; }
    public bool IsFound => _book is not null;
    public Book Book => _book ?? throw new InvalidOperationException("Book not found.");
    public IBrush? CoverFallback { get; }
    public IReadOnlyList<StatusChoiceViewModel> StatusChoices { get; }
    public ConnectionsViewModel? Connections { get; }
    public CoverPickerViewModel? CoverPicker { get; }
    public AnnotationsViewModel? Annotations { get; }

    public string Title => _book?.Title ?? "";

    public string AuthorName =>
        _book is not null && _workspace.Library.Authors.TryGetValue(_book.AuthorId, out var a)
            ? a.Name
            : "";

    public string Nationality =>
        _book is not null && _workspace.Library.Authors.TryGetValue(_book.AuthorId, out var a)
            ? a.Nationality
            : "";

    /// <summary>"Name · Nationality", or just the name when no nationality is known.</summary>
    public string AuthorLine =>
        Nationality.Length > 0 ? $"{AuthorName} · {Nationality}" : AuthorName;

    public string OriginalLanguage => _book?.OriginalLanguage ?? "";
    public string Edition => _book?.Edition ?? "";
    public IReadOnlyList<string> Styles => _book?.Styles ?? [];
    public bool HasCover => Cover is not null;
    public bool HasOriginalLanguage => OriginalLanguage.Length > 0;
    public bool HasEdition => Edition.Length > 0;
    public bool HasStyles => Styles.Count > 0;

    public bool IsAnnotationsTab => SelectedTab == DetailTab.Annotations;
    public bool IsConnectionsTab => SelectedTab == DetailTab.Connections;

    public ReadingStatus Status => _book?.Status ?? ReadingStatus.Planned;
    public bool ShowStarted => BookStatusRules.ShowsStarted(Status);
    public bool ShowFinished => BookStatusRules.ShowsFinished(Status);
    public bool ShowReason => BookStatusRules.ShowsReason(Status);
    public bool ShowDatesDisplay => ShowStarted && !IsEditingDates;
    public bool ShowDatesEditor => ShowStarted && IsEditingDates;
    public bool ShowRatingDisplay => !IsEditingRating;

    public string StartedText => Display(_book?.StartedAt);
    public string FinishedText => Display(_book?.FinishedAt);
    public string RatingText => _book?.Rating is { } r ? $"{r} / 10" : "not rated";

    /// <summary>The free-text reason for abandoning the book.</summary>
    public string AbandonedReason
    {
        get => _book?.AbandonedReason ?? "";
        set
        {
            if (_book is null || !ShowReason || (_book.AbandonedReason ?? "") == value)
                return;

            _book.AbandonedReason = value.Length == 0 ? null : value;
            _workspaces.RequestSave();
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Handles the Escape key for this page: closes the open annotation modal (or backs out of what is
    /// in progress inside it), else the cover picker. Returns whether it did anything.
    /// </summary>
    public bool HandleEscape()
    {
        if (Annotations?.OpenNote is { } modal)
        {
            modal.HandleEscape();
            return true;
        }

        if (CoverPicker is { IsOpen: true } picker)
        {
            picker.CloseCommand.Execute(null);
            return true;
        }

        if (IsConfirmingDelete)
        {
            IsConfirmingDelete = false;
            return true;
        }

        return false;
    }

    /// <summary>
    /// The sentence shown while confirming a delete: names the book and says its annotations go too.
    /// </summary>
    public string DeleteWarning =>
        $"Delete “{Title}” from your library? All annotations will be deleted. This cannot be undone.";

    /// <summary>Asks for confirmation before deleting the book.</summary>
    [RelayCommand]
    private void AskDelete() => IsConfirmingDelete = true;

    /// <summary>Backs out of the delete confirmation.</summary>
    [RelayCommand]
    private void CancelDelete() => IsConfirmingDelete = false;

    /// <summary>Deletes the book (with its cover, annotations and, if orphaned, its author) and returns to the library.</summary>
    [RelayCommand]
    private void ConfirmDelete()
    {
        if (_book is null)
            return;

        _workspace.RemoveBook(_book.Id);
        _workspaces.RequestSave();
        _navigator.ShowLibrary();
    }

    /// <summary>Goes back to the library grid.</summary>
    [RelayCommand]
    private void Back() => _navigator.ShowLibrary();

    /// <summary>Selects the annotations tab.</summary>
    [RelayCommand]
    private void ShowAnnotations() => SelectedTab = DetailTab.Annotations;

    /// <summary>Selects the connections tab.</summary>
    [RelayCommand]
    private void ShowConnections() => SelectedTab = DetailTab.Connections;

    /// <summary>Opens the full graph with this book's author preselected.</summary>
    [RelayCommand]
    private void ViewGraph() =>
        _navigator.ShowGraph(_book is null ? null : GraphNodeId.Author(_book.AuthorId));

    /// <summary>Opens the date editor, or validates and applies it when already open.</summary>
    [RelayCommand]
    private void ToggleDatesEdit()
    {
        if (_book is null)
            return;

        if (!IsEditingDates)
        {
            StartedInput = MonthYear.Format(_book.StartedAt);
            FinishedInput = MonthYear.Format(_book.FinishedAt);
            DatesError = "";
            IsEditingDates = true;
            return;
        }

        if (
            !MonthYear.TryParse(StartedInput, out var started)
            || (ShowFinished && !MonthYear.TryParse(FinishedInput, out _))
        )
        {
            DatesError = "use a month and year, like Feb 2026";
            return;
        }

        _book.StartedAt = started;
        if (ShowFinished)
        {
            MonthYear.TryParse(FinishedInput, out var finished);
            _book.FinishedAt = finished;
        }

        IsEditingDates = false;
        DatesError = "";
        OnPropertyChanged(nameof(StartedText));
        OnPropertyChanged(nameof(FinishedText));
        _workspaces.RequestSave();
    }

    /// <summary>Opens the rating editor, or validates and applies it when already open.</summary>
    [RelayCommand]
    private void ToggleRatingEdit()
    {
        if (_book is null)
            return;

        if (!IsEditingRating)
        {
            RatingInput = _book.Rating?.ToString() ?? "";
            RatingError = "";
            IsEditingRating = true;
            return;
        }

        var text = RatingInput.Trim();
        if (text.Length == 0)
            _book.Rating = null;
        else if (int.TryParse(text, out var value) && value is >= 0 and <= 10)
            _book.Rating = value;
        else
        {
            RatingError = "enter a whole number from 0 to 10, or leave empty";
            return;
        }

        IsEditingRating = false;
        RatingError = "";
        OnPropertyChanged(nameof(RatingText));
        _workspaces.RequestSave();
    }

    /// <summary>Switches the reading status, clearing fields that no longer apply.</summary>
    private void PickStatus(ReadingStatus status)
    {
        if (_book is null || _book.Status == status)
            return;

        _stashedStarted = _book.StartedAt ?? _stashedStarted;
        _stashedFinished = _book.FinishedAt ?? _stashedFinished;
        _stashedReason = _book.AbandonedReason ?? _stashedReason;

        BookStatusRules.Apply(_book, status);
        if (BookStatusRules.ShowsStarted(status))
            _book.StartedAt ??= _stashedStarted;
        if (BookStatusRules.ShowsFinished(status))
            _book.FinishedAt ??= _stashedFinished;
        if (BookStatusRules.ShowsReason(status))
            _book.AbandonedReason ??= _stashedReason;

        IsEditingDates = false;
        foreach (var choice in StatusChoices)
            choice.IsActive = choice.Status == status;

        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(ShowStarted));
        OnPropertyChanged(nameof(ShowFinished));
        OnPropertyChanged(nameof(ShowReason));
        OnPropertyChanged(nameof(ShowDatesDisplay));
        OnPropertyChanged(nameof(ShowDatesEditor));
        OnPropertyChanged(nameof(StartedText));
        OnPropertyChanged(nameof(FinishedText));
        OnPropertyChanged(nameof(AbandonedReason));
        _workspaces.RequestSave();
    }

    /// <summary>Stores a new cover for the book, shows it and saves.</summary>
    private void ReplaceCover(byte[] webp)
    {
        if (_book is null)
            return;

        _workspace.SetCover(_book.Id, webp);
        Cover = CoverImages.Load(_workspace, _book.Id, DetailCoverWidth);
        OnPropertyChanged(nameof(HasCover));
        _workspaces.RequestSave();
    }

    /// <summary>Formats a stored month, or a dash when none is set.</summary>
    private static string Display(string? stored) =>
        stored is null ? "—" : MonthYear.Format(stored);
}
