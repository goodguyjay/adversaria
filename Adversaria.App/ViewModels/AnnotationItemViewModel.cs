using Adversaria.Core.Model;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Adversaria.App.ViewModels;

/// <summary>Formats annotation timestamps for display.</summary>
public static class AnnotationDates
{
    /// <summary>Formats as "Oct 3", adding the year when it differs from <paramref name="now"/>'s.</summary>
    public static string Format(DateTime createdAtUtc, DateTime now)
    {
        var local = createdAtUtc.ToLocalTime();
        return local.Year == now.ToLocalTime().Year
            ? local.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)
            : local.ToString("MMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture);
    }
}

/// <summary>A reply shown under an annotation in the modal; it can be edited and deleted in place.</summary>
public sealed partial class ReplyViewModel : ViewModelBase
{
    /// <summary>The label every reply gets when none was chosen; hidden in the UI.</summary>
    public const string DefaultLabel = "note";

    private readonly Action<ReplyViewModel> _changed;
    private readonly Action<ReplyViewModel> _deleted;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsViewing))]
    public partial bool IsEditing { get; set; }

    [ObservableProperty]
    public partial string EditText { get; set; } = "";

    [ObservableProperty]
    public partial bool IsConfirmingDelete { get; set; }

    /// <summary>
    /// Wraps a reply. <paramref name="changed"/> runs after its text was edited and
    /// <paramref name="deleted"/> after the user confirmed deleting it.
    /// </summary>
    public ReplyViewModel(
        Reply reply,
        DateTime now,
        Action<ReplyViewModel> changed,
        Action<ReplyViewModel> deleted
    )
    {
        Reply = reply;
        _changed = changed;
        _deleted = deleted;
        DateText = AnnotationDates.Format(reply.CreatedAt, now);
    }

    public Reply Reply { get; }

    public string Label => Reply.Label;
    public string Text => Reply.Text;
    public string DateText { get; }
    public bool HasLabel => Reply.Label.Length > 0 && Reply.Label != DefaultLabel;
    public bool IsViewing => !IsEditing;
    public bool CanSaveEdit => EditText.Trim().Length > 0;

    /// <summary>Starts editing, filling the box with the current text.</summary>
    [RelayCommand]
    private void StartEdit()
    {
        EditText = Reply.Text;
        IsConfirmingDelete = false;
        IsEditing = true;
    }

    /// <summary>Leaves edit mode without saving.</summary>
    [RelayCommand]
    private void CancelEdit() => IsEditing = false;

    /// <summary>Applies the edited text (it must not be empty) and notifies the owner.</summary>
    [RelayCommand]
    private void SaveEdit()
    {
        if (!CanSaveEdit)
            return;

        Reply.Text = EditText.Trim();
        IsEditing = false;
        OnPropertyChanged(nameof(Text));
        _changed(this);
    }

    /// <summary>Asks for confirmation before deleting.</summary>
    [RelayCommand]
    private void AskDelete()
    {
        IsEditing = false;
        IsConfirmingDelete = true;
    }

    /// <summary>Backs out of the delete confirmation.</summary>
    [RelayCommand]
    private void CancelDelete() => IsConfirmingDelete = false;

    /// <summary>Tells the owner to remove this reply.</summary>
    [RelayCommand]
    private void ConfirmDelete() => _deleted(this);

    /// <summary>Re-evaluates whether the edit can be saved as the text changes.</summary>
    partial void OnEditTextChanged(string value) => OnPropertyChanged(nameof(CanSaveEdit));
}

/// <summary>One annotation card in the list.</summary>
public sealed class AnnotationItemViewModel : ViewModelBase
{
    private readonly Action<AnnotationItemViewModel> _open;

    /// <summary>Wraps an annotation; <paramref name="open"/> runs when the card is clicked.</summary>
    public AnnotationItemViewModel(
        Annotation annotation,
        DateTime now,
        Action<AnnotationItemViewModel> open
    )
    {
        Annotation = annotation;
        _open = open;
        Title = annotation.Title;
        Label = annotation.Label;
        Page = annotation.Page;
        Note = annotation.Note;
        Quote = annotation.Quote;
        DateText = AnnotationDates.Format(annotation.CreatedAt, now);
        ReplyCount = annotation.Replies.Count;
        OpenCommand = new CommunityToolkit.Mvvm.Input.RelayCommand(() => _open(this));
    }

    public Annotation Annotation { get; }
    public string Title { get; }
    public string Label { get; }
    public string Page { get; }
    public string Note { get; }
    public string Quote { get; }
    public string DateText { get; }
    public int ReplyCount { get; }
    public bool HasTitle => Title.Length > 0;
    public bool HasPage => Page.Length > 0;
    public bool HasNote => Note.Length > 0;
    public bool HasQuote => Quote.Length > 0;
    public bool HasReplies => ReplyCount > 0;
    public string PageText => "p. " + Page;
    public string ReplySummary =>
        ReplyCount == 1 ? "1 note on this" : $"{ReplyCount} notes on this";
    public IRelayCommand OpenCommand { get; }
}
