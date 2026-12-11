using System.Collections.ObjectModel;
using Adversaria.App.Services;
using Adversaria.Core.Model;
using Adversaria.Core.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Adversaria.App.ViewModels;

/// <summary>A label shown under the composer that fills the label field when clicked.</summary>
public sealed class LabelSuggestionViewModel : ViewModelBase
{
    /// <summary>Creates a suggestion. <paramref name="pick"/> receives the label.</summary>
    public LabelSuggestionViewModel(string label, Action<string> pick)
    {
        Label = label;
        PickCommand = new RelayCommand(() => pick(label));
    }

    public string Label { get; }
    public IRelayCommand PickCommand { get; }
}

/// <summary>The annotations section of a book's detail page: composer, search, list and modal.</summary>
public sealed partial class AnnotationsViewModel : ViewModelBase
{
    private static readonly string[] DefaultSuggestions =
    [
        "insight",
        "cross-reference",
        "question",
    ];

    private readonly WorkspaceService _workspaces;
    private readonly Book _book;
    private readonly TimeProvider _time;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ComposerButtonText))]
    public partial bool IsComposerOpen { get; set; }

    [ObservableProperty]
    public partial string Title { get; set; } = "";

    [ObservableProperty]
    public partial string Label { get; set; } = "";

    [ObservableProperty]
    public partial string Page { get; set; } = "";

    [ObservableProperty]
    public partial string Note { get; set; } = "";

    [ObservableProperty]
    public partial string Quote { get; set; } = "";

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOpenNote))]
    public partial AnnotationModalViewModel? OpenNote { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoMatches))]
    [NotifyPropertyChangedFor(nameof(HasNone))]
    public partial int VisibleCount { get; set; }

    /// <summary>Creates the section for a book. The clock is injectable for tests.</summary>
    public AnnotationsViewModel(WorkspaceService workspaces, Book book, TimeProvider? time = null)
    {
        _workspaces = workspaces;
        _book = book;
        _time = time ?? TimeProvider.System;
        Reload();
    }

    public ObservableCollection<AnnotationItemViewModel> Items { get; } = [];
    public ObservableCollection<LabelSuggestionViewModel> Suggestions { get; } = [];

    /// <summary>Raised after a save so the view can scroll the newest annotation into sight.</summary>
    public event EventHandler? ScrollToEndRequested;

    public bool HasOpenNote => OpenNote is not null;
    public string ComposerButtonText => IsComposerOpen ? "− close" : "+ new annotation";

    /// <summary>True when the book has no annotations at all.</summary>
    public bool HasNone => _book.Annotations.Count == 0;

    /// <summary>True when annotations exist but the search hides all of them.</summary>
    public bool HasNoMatches => _book.Annotations.Count > 0 && VisibleCount == 0;

    /// <summary>The composer can save once it has a title, note or quote.</summary>
    public bool CanSave => Title.Trim().Length + Note.Trim().Length + Quote.Trim().Length > 0;

    /// <summary>Opens or closes the composer.</summary>
    [RelayCommand]
    private void ToggleComposer()
    {
        IsComposerOpen = !IsComposerOpen;
        if (IsComposerOpen)
            RebuildSuggestions();
    }

    /// <summary>Closes the composer and discards what was typed.</summary>
    [RelayCommand]
    private void CancelComposer()
    {
        ClearComposer();
        IsComposerOpen = false;
    }

    /// <summary>Adds the annotation described by the composer and saves.</summary>
    [RelayCommand]
    private void Save()
    {
        if (!CanSave)
            return;

        _book.Annotations.Add(
            new Annotation
            {
                Id = Ids.NewAnnotationId(),
                Title = Title.Trim(),
                Label = Label.Trim().Length == 0 ? ReplyViewModel.DefaultLabel : Label.Trim(),
                Page = Page.Trim(),
                Note = Note.Trim(),
                Quote = Quote.Trim(),
                CreatedAt = _time.GetUtcNow().UtcDateTime,
            }
        );
        _workspaces.RequestSave();
        ClearComposer();
        IsComposerOpen = false;
        SearchText = "";
        Reload();
        ScrollToEndRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Closes the open annotation modal.</summary>
    public void CloseModal() => OpenNote = null;

    /// <summary>Opens the modal for a card.</summary>
    private void Open(AnnotationItemViewModel item) =>
        OpenNote = new AnnotationModalViewModel(
            _workspaces,
            _book,
            item.Annotation,
            _time,
            Reload,
            CloseModal
        );

    /// <summary>Rebuilds the list from the book, applying the search.</summary>
    private void Reload()
    {
        var now = _time.GetUtcNow().UtcDateTime;
        Items.Clear();
        foreach (
            var annotation in _book.Annotations.Where(a => AnnotationSearch.Matches(a, SearchText))
        )
            Items.Add(new AnnotationItemViewModel(annotation, now, Open));

        VisibleCount = Items.Count;
        OnPropertyChanged(nameof(HasNone));
        OnPropertyChanged(nameof(HasNoMatches));
    }

    /// <summary>Refills the suggestion chips from the labels in use plus the defaults.</summary>
    private void RebuildSuggestions()
    {
        var labels = AnnotationSearch
            .UsedLabels(_workspaces.Current?.Library ?? new Library())
            .Concat(DefaultSuggestions)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(6);
        Suggestions.Clear();
        foreach (var label in labels)
            Suggestions.Add(new LabelSuggestionViewModel(label, picked => Label = picked));
    }

    /// <summary>Empties every composer field.</summary>
    private void ClearComposer()
    {
        Title = "";
        Label = "";
        Page = "";
        Note = "";
        Quote = "";
    }

    /// <summary>Re-filters the list while typing in the search box.</summary>
    partial void OnSearchTextChanged(string value) => Reload();

    /// <summary>Re-evaluates whether the composer can be saved.</summary>
    partial void OnTitleChanged(string value) => OnPropertyChanged(nameof(CanSave));

    /// <summary>Re-evaluates whether the composer can be saved.</summary>
    partial void OnNoteChanged(string value) => OnPropertyChanged(nameof(CanSave));

    /// <summary>Re-evaluates whether the composer can be saved.</summary>
    partial void OnQuoteChanged(string value) => OnPropertyChanged(nameof(CanSave));
}
