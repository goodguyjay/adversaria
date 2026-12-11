using System.Collections.ObjectModel;
using Adversaria.App.Services;
using Adversaria.Core.Model;
using Adversaria.Core.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Adversaria.App.ViewModels;

/// <summary>The centered modal for one annotation: view, edit in place, delete, and reply.</summary>
public sealed partial class AnnotationModalViewModel : ViewModelBase
{
    private readonly WorkspaceService _workspaces;
    private readonly Book _book;
    private readonly TimeProvider _time;
    private readonly Action _changed;
    private readonly Action _close;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsViewing))]
    public partial bool IsEditing { get; set; }

    [ObservableProperty]
    public partial bool IsConfirmingDelete { get; set; }

    [ObservableProperty]
    public partial string EditTitle { get; set; } = "";

    [ObservableProperty]
    public partial string EditLabel { get; set; } = "";

    [ObservableProperty]
    public partial string EditPage { get; set; } = "";

    [ObservableProperty]
    public partial string EditNote { get; set; } = "";

    [ObservableProperty]
    public partial string EditQuote { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddReplyCommand))]
    public partial string NewReply { get; set; } = "";

    /// <summary>Opens the modal for an annotation of the given book.</summary>
    /// <param name="changed">Runs after the annotation was edited, replied to or deleted.</param>
    /// <param name="close">Runs when the modal should disappear.</param>
    public AnnotationModalViewModel(
        WorkspaceService workspaces,
        Book book,
        Annotation annotation,
        TimeProvider time,
        Action changed,
        Action close
    )
    {
        _workspaces = workspaces;
        _book = book;
        Annotation = annotation;
        _time = time;
        _changed = changed;
        _close = close;
        RebuildReplies();
    }

    public Annotation Annotation { get; }
    public ObservableCollection<ReplyViewModel> Replies { get; } = [];
    public bool IsViewing => !IsEditing;
    public string Title => Annotation.Title;
    public string Label => Annotation.Label;
    public string Note => Annotation.Note;
    public string Quote => Annotation.Quote;
    public bool HasTitle => Title.Length > 0;
    public bool HasNote => Note.Length > 0;
    public bool HasQuote => Quote.Length > 0;
    public bool HasPage => Annotation.Page.Length > 0;
    public string PageText => "p. " + Annotation.Page;
    public string DateText =>
        AnnotationDates.Format(Annotation.CreatedAt, _time.GetUtcNow().UtcDateTime);

    /// <summary>Whether the edit form has enough content to be saved.</summary>
    public bool CanSaveEdit =>
        EditTitle.Trim().Length + EditNote.Trim().Length + EditQuote.Trim().Length > 0;

    /// <summary>Starts editing, filling the form from the annotation.</summary>
    [RelayCommand]
    private void StartEdit()
    {
        EditTitle = Annotation.Title;
        EditLabel = Annotation.Label;
        EditPage = Annotation.Page;
        EditNote = Annotation.Note;
        EditQuote = Annotation.Quote;
        IsConfirmingDelete = false;
        IsEditing = true;
    }

    /// <summary>Leaves edit mode without saving.</summary>
    [RelayCommand]
    private void CancelEdit() => IsEditing = false;

    /// <summary>Applies the edit form to the annotation and saves.</summary>
    [RelayCommand]
    private void SaveEdit()
    {
        if (!CanSaveEdit)
            return;

        Annotation.Title = EditTitle.Trim();
        Annotation.Label =
            EditLabel.Trim().Length == 0 ? ReplyViewModel.DefaultLabel : EditLabel.Trim();
        Annotation.Page = EditPage.Trim();
        Annotation.Note = EditNote.Trim();
        Annotation.Quote = EditQuote.Trim();
        IsEditing = false;
        RaiseAnnotationChanged();
    }

    /// <summary>Asks for confirmation before deleting.</summary>
    [RelayCommand]
    private void AskDelete() => IsConfirmingDelete = true;

    /// <summary>Backs out of the delete confirmation.</summary>
    [RelayCommand]
    private void CancelDelete() => IsConfirmingDelete = false;

    /// <summary>Deletes the annotation (and its replies) and closes the modal.</summary>
    [RelayCommand]
    private void ConfirmDelete()
    {
        _book.Annotations.Remove(Annotation);
        _workspaces.RequestSave();
        _changed();
        _close();
    }

    /// <summary>Closes the modal.</summary>
    [RelayCommand]
    private void Close() => _close();

    /// <summary>Appends a reply to the annotation.</summary>
    [RelayCommand(CanExecute = nameof(CanAddReply))]
    private void AddReply()
    {
        Annotation.Replies.Add(
            new Reply
            {
                Id = Ids.NewReplyId(),
                Label = ReplyViewModel.DefaultLabel,
                Text = NewReply.Trim(),
                CreatedAt = _time.GetUtcNow().UtcDateTime,
            }
        );
        NewReply = "";
        RebuildReplies();
        _workspaces.RequestSave();
        _changed();
    }

    /// <summary>A reply needs some text.</summary>
    private bool CanAddReply() => NewReply.Trim().Length > 0;

    /// <summary>Refreshes the displayed fields after a change and notifies the list.</summary>
    private void RaiseAnnotationChanged()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(Note));
        OnPropertyChanged(nameof(Quote));
        OnPropertyChanged(nameof(HasTitle));
        OnPropertyChanged(nameof(HasNote));
        OnPropertyChanged(nameof(HasQuote));
        OnPropertyChanged(nameof(HasPage));
        OnPropertyChanged(nameof(PageText));
        _workspaces.RequestSave();
        _changed();
    }

    /// <summary>Rebuilds the reply list from the annotation.</summary>
    private void RebuildReplies()
    {
        var now = _time.GetUtcNow().UtcDateTime;
        Replies.Clear();
        foreach (var reply in Annotation.Replies)
            Replies.Add(new ReplyViewModel(reply, now, OnReplyEdited, OnReplyDeleted));
    }

    /// <summary>Saves after a reply's text was edited.</summary>
    private void OnReplyEdited(ReplyViewModel reply)
    {
        _workspaces.RequestSave();
        _changed();
    }

    /// <summary>Removes a confirmed-deleted reply from the annotation and saves.</summary>
    private void OnReplyDeleted(ReplyViewModel reply)
    {
        Annotation.Replies.Remove(reply.Reply);
        RebuildReplies();
        _workspaces.RequestSave();
        _changed();
    }

    /// <summary>
    /// Handles the Escape key: backs out of the innermost thing in progress (a reply edit, a delete
    /// confirmation, a note edit) and, when nothing is, closes the modal.
    /// </summary>
    public void HandleEscape()
    {
        if (Replies.FirstOrDefault(r => r.IsEditing || r.IsConfirmingDelete) is { } reply)
        {
            reply.IsEditing = false;
            reply.IsConfirmingDelete = false;
        }
        else if (IsConfirmingDelete)
            IsConfirmingDelete = false;
        else if (IsEditing)
            IsEditing = false;
        else
            _close();
    }

    /// <summary>Re-evaluates whether the edit form can be saved after any field changed.</summary>
    partial void OnEditTitleChanged(string value) => OnPropertyChanged(nameof(CanSaveEdit));

    /// <summary>Re-evaluates whether the edit form can be saved.</summary>
    partial void OnEditNoteChanged(string value) => OnPropertyChanged(nameof(CanSaveEdit));

    /// <summary>Re-evaluates whether the edit form can be saved.</summary>
    partial void OnEditQuoteChanged(string value) => OnPropertyChanged(nameof(CanSaveEdit));
}
