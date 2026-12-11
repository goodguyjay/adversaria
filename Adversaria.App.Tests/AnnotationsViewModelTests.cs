using Adversaria.App.Tests.Support;
using Adversaria.App.ViewModels;
using Adversaria.Core.Model;
using Adversaria.Core.Storage;
using NSubstitute;

namespace Adversaria.App.Tests;

public sealed class AnnotationsViewModelTests
{
    /// <summary>Opens the sample library (with one annotated book) and returns the annotations section.</summary>
    private static (AnnotationsViewModel Annotations, string Path, ManualTimeProvider Clock) Open(
        AppHost host
    )
    {
        var path = host.WriteWorkspace(
            "lib.adversaria",
            w =>
            {
                SampleLibrary.Fill(w);
                w.Library.Books[0].Annotations =
                [
                    new Annotation
                    {
                        Id = "a_1",
                        Title = "Raskolnikov's rationalization",
                        Label = "insight",
                        Page = "82",
                        CreatedAt = new DateTime(2026, 10, 3, 12, 0, 0, DateTimeKind.Utc),
                        Note = "He rationalizes the crime before he even commits it.",
                        Replies =
                        [
                            new Reply
                            {
                                Id = "r_1",
                                Label = "cross-reference",
                                Text = "Ties into Porfiry.",
                                CreatedAt = new DateTime(2026, 10, 4, 12, 0, 0, DateTimeKind.Utc),
                            },
                        ],
                    },
                    new Annotation
                    {
                        Id = "a_2",
                        Label = "question",
                        Page = "365",
                        CreatedAt = new DateTime(2026, 10, 19, 12, 0, 0, DateTimeKind.Utc),
                        Note = "Is Porfiry's interrogation a game?",
                    },
                    new Annotation
                    {
                        Id = "a_3",
                        Title = "On guilt",
                        Label = "quote",
                        Page = "310",
                        CreatedAt = new DateTime(2026, 10, 14, 12, 0, 0, DateTimeKind.Utc),
                        Quote = "the weight of what I've done follows me",
                    },
                ];
            }
        );
        host.Open(path);
        var clock = new ManualTimeProvider();
        var annotations = new AnnotationsViewModel(
            host.Workspaces,
            host.Workspaces.Current!.Library.Books[0],
            clock
        );
        return (annotations, path, clock);
    }

    /// <summary>The list shows the stored annotations in order with display fields prepared.</summary>
    [Fact]
    public void Items_AreListedInOrder()
    {
        using var host = new AppHost();
        var (annotations, _, _) = Open(host);

        Assert.Equal(3, annotations.Items.Count);
        var first = annotations.Items[0];
        Assert.Equal("Raskolnikov's rationalization", first.Title);
        Assert.Equal("p. 82", first.PageText);
        Assert.Equal("Oct 3", first.DateText);
        Assert.Equal("1 note on this", first.ReplySummary);
        Assert.True(first.HasNote);
        Assert.False(first.HasQuote);
        Assert.True(annotations.Items[2].HasQuote);
        Assert.False(annotations.Items[1].HasTitle);
        Assert.False(annotations.HasNone);
    }

    /// <summary>Dates from another year include the year.</summary>
    [Fact]
    public void DateFormat_AddsYearWhenDifferent()
    {
        var now = new DateTime(2026, 10, 23, 12, 0, 0, DateTimeKind.Utc);

        Assert.Equal(
            "Mar 5",
            AnnotationDates.Format(new DateTime(2026, 3, 5, 12, 0, 0, DateTimeKind.Utc), now)
        );
        Assert.Equal(
            "Mar 5, 2025",
            AnnotationDates.Format(new DateTime(2025, 3, 5, 12, 0, 0, DateTimeKind.Utc), now)
        );
    }

    /// <summary>The composer can only be saved with a title, a note or a quote.</summary>
    [Fact]
    public void CanSave_NeedsSomeContent()
    {
        using var host = new AppHost();
        var (annotations, _, _) = Open(host);

        Assert.False(annotations.CanSave);
        annotations.Label = "insight";
        annotations.Page = "12";
        Assert.False(annotations.CanSave);

        annotations.Title = "Just a title";
        Assert.True(annotations.CanSave);
        annotations.Title = "";
        annotations.Note = "a note";
        Assert.True(annotations.CanSave);
        annotations.Note = "";
        annotations.Quote = "a quote";
        Assert.True(annotations.CanSave);
    }

    /// <summary>Saving appends a trimmed annotation, persists it and resets the composer.</summary>
    [Fact]
    public void Save_AddsAnnotationAndPersists()
    {
        using var host = new AppHost();
        var (annotations, path, clock) = Open(host);
        var scrolled = false;
        annotations.ScrollToEndRequested += (_, _) => scrolled = true;
        annotations.ToggleComposerCommand.Execute(null);
        Assert.True(annotations.IsComposerOpen);
        Assert.Equal("− close", annotations.ComposerButtonText);

        annotations.Title = "  New thought ";
        annotations.Label = " insight ";
        annotations.Page = " 12 ";
        annotations.Note = " body ";
        annotations.Quote = " exact line ";
        annotations.SaveCommand.Execute(null);
        host.Workspaces.Flush();

        Assert.False(annotations.IsComposerOpen);
        Assert.Equal("+ new annotation", annotations.ComposerButtonText);
        Assert.True(scrolled);
        Assert.Equal(4, annotations.Items.Count);
        Assert.Equal("", annotations.Title);
        Assert.Equal("", annotations.Note);
        var saved = Workspace.Open(path).Library.Books[0].Annotations.Last();
        Assert.Matches("^a_[0-9a-z]{10}$", saved.Id);
        Assert.Equal("New thought", saved.Title);
        Assert.Equal("insight", saved.Label);
        Assert.Equal("12", saved.Page);
        Assert.Equal("body", saved.Note);
        Assert.Equal("exact line", saved.Quote);
        Assert.Equal(clock.GetUtcNow().UtcDateTime, saved.CreatedAt);
    }

    /// <summary>A note with no label gets the default label, title plus label alone is valid.</summary>
    [Fact]
    public void Save_DefaultsLabelAndAllowsTitleOnly()
    {
        using var host = new AppHost();
        var (annotations, _, _) = Open(host);

        annotations.Title = "Only a title";
        annotations.SaveCommand.Execute(null);

        var saved = annotations.Items.Last().Annotation;
        Assert.Equal("note", saved.Label);
        Assert.Equal("", saved.Note);
        Assert.Equal("", saved.Quote);
    }

    /// <summary>Saving with nothing typed does nothing, cancelling discards what was typed.</summary>
    [Fact]
    public void SaveWithoutContent_DoesNothing_AndCancelDiscards()
    {
        using var host = new AppHost();
        var (annotations, _, _) = Open(host);

        annotations.SaveCommand.Execute(null);
        Assert.Equal(3, annotations.Items.Count);

        annotations.ToggleComposerCommand.Execute(null);
        annotations.Note = "draft";
        annotations.CancelComposerCommand.Execute(null);

        Assert.False(annotations.IsComposerOpen);
        Assert.Equal("", annotations.Note);
    }

    /// <summary>Suggested labels list the used ones first, then the defaults, without duplicates.</summary>
    [Fact]
    public void Suggestions_PreferUsedLabels()
    {
        using var host = new AppHost();
        var (annotations, _, _) = Open(host);

        annotations.ToggleComposerCommand.Execute(null);

        var labels = annotations.Suggestions.Select(s => s.Label).ToList();
        Assert.Equal(["insight", "question", "quote", "cross-reference"], labels);

        annotations.Suggestions[1].PickCommand.Execute(null);
        Assert.Equal("question", annotations.Label);
    }

    /// <summary>Search filters by label, text, title and reply text, and reports empty results.</summary>
    [Fact]
    public void Search_FiltersTheList()
    {
        using var host = new AppHost();
        var (annotations, _, _) = Open(host);

        annotations.SearchText = "guilt";
        Assert.Equal(["a_3"], annotations.Items.Select(i => i.Annotation.Id));

        annotations.SearchText = "question";
        Assert.Equal(["a_2"], annotations.Items.Select(i => i.Annotation.Id));

        annotations.SearchText = "porfiry";
        Assert.Equal(["a_1", "a_2"], annotations.Items.Select(i => i.Annotation.Id));

        annotations.SearchText = "zzz";
        Assert.True(annotations.HasNoMatches);
        Assert.False(annotations.HasNone);

        annotations.SearchText = "";
        Assert.Equal(3, annotations.Items.Count);
    }

    /// <summary>Clicking a card opens the modal for that annotation and closing hides it.</summary>
    [Fact]
    public void OpeningACard_ShowsTheModal()
    {
        using var host = new AppHost();
        var (annotations, _, _) = Open(host);

        annotations.Items[0].OpenCommand.Execute(null);

        Assert.True(annotations.HasOpenNote);
        var modal = annotations.OpenNote!;
        Assert.Equal("Raskolnikov's rationalization", modal.Title);
        Assert.Single(modal.Replies);
        Assert.True(modal.Replies[0].HasLabel);
        modal.CloseCommand.Execute(null);
        Assert.False(annotations.HasOpenNote);
    }

    /// <summary>Editing in place saves changes, updates the list and can be canceled.</summary>
    [Fact]
    public void Modal_EditSavesAndCancelDiscards()
    {
        using var host = new AppHost();
        var (annotations, path, _) = Open(host);
        annotations.Items[1].OpenCommand.Execute(null);
        var modal = annotations.OpenNote!;

        modal.StartEditCommand.Execute(null);
        Assert.True(modal.IsEditing);
        Assert.False(modal.IsViewing);
        Assert.Equal("Is Porfiry's interrogation a game?", modal.EditNote);
        modal.EditNote = "changed";
        modal.CancelEditCommand.Execute(null);
        Assert.Equal("Is Porfiry's interrogation a game?", modal.Note);

        modal.StartEditCommand.Execute(null);
        modal.EditTitle = " Interrogation ";
        modal.EditLabel = "";
        modal.EditNote = "A game, surely.";
        modal.EditQuote = "";
        modal.SaveEditCommand.Execute(null);
        host.Workspaces.Flush();

        Assert.False(modal.IsEditing);
        Assert.Equal("Interrogation", modal.Title);
        Assert.Equal("Interrogation", annotations.Items[1].Title);
        var saved = Workspace.Open(path).Library.Books[0].Annotations[1];
        Assert.Equal("A game, surely.", saved.Note);
        Assert.Equal("note", saved.Label);
    }

    /// <summary>An edit that empties title, note and quote cannot be saved.</summary>
    [Fact]
    public void Modal_EditNeedsContent()
    {
        using var host = new AppHost();
        var (annotations, _, _) = Open(host);
        annotations.Items[1].OpenCommand.Execute(null);
        var modal = annotations.OpenNote!;

        modal.StartEditCommand.Execute(null);
        modal.EditNote = "";

        Assert.False(modal.CanSaveEdit);
        modal.SaveEditCommand.Execute(null);
        Assert.True(modal.IsEditing);
        Assert.Equal("Is Porfiry's interrogation a game?", modal.Annotation.Note);
    }

    /// <summary>Delete asks for confirmation first, can be backed out of, and then removes the annotation.</summary>
    [Fact]
    public void Modal_DeleteNeedsConfirmation()
    {
        using var host = new AppHost();
        var (annotations, path, _) = Open(host);
        annotations.Items[0].OpenCommand.Execute(null);
        var modal = annotations.OpenNote!;

        modal.AskDeleteCommand.Execute(null);
        Assert.True(modal.IsConfirmingDelete);
        modal.CancelDeleteCommand.Execute(null);
        Assert.False(modal.IsConfirmingDelete);
        Assert.Equal(3, annotations.Items.Count);

        modal.AskDeleteCommand.Execute(null);
        modal.ConfirmDeleteCommand.Execute(null);
        host.Workspaces.Flush();

        Assert.False(annotations.HasOpenNote);
        Assert.Equal(["a_2", "a_3"], annotations.Items.Select(i => i.Annotation.Id));
        Assert.Equal(2, Workspace.Open(path).Library.Books[0].Annotations.Count);
    }

    /// <summary>Adding a reply appends it with the default label, persists it and clears the box.</summary>
    [Fact]
    public void Modal_AddReply()
    {
        using var host = new AppHost();
        var (annotations, path, clock) = Open(host);
        annotations.Items[1].OpenCommand.Execute(null);
        var modal = annotations.OpenNote!;
        Assert.False(modal.AddReplyCommand.CanExecute(null));

        modal.NewReply = "  Worth rereading. ";
        Assert.True(modal.AddReplyCommand.CanExecute(null));
        modal.AddReplyCommand.Execute(null);
        host.Workspaces.Flush();

        Assert.Equal("", modal.NewReply);
        var reply = Assert.Single(modal.Replies);
        Assert.Equal("Worth rereading.", reply.Text);
        Assert.False(reply.HasLabel);
        Assert.Equal("1 note on this", annotations.Items[1].ReplySummary);
        var saved = Workspace.Open(path).Library.Books[0].Annotations[1].Replies.Single();
        Assert.Matches("^r_[0-9a-z]{10}$", saved.Id);
        Assert.Equal("note", saved.Label);
        Assert.Equal(clock.GetUtcNow().UtcDateTime, saved.CreatedAt);
    }

    /// <summary>A reply with a custom label (from older data) shows that label.</summary>
    [Fact]
    public void Modal_ShowsCustomReplyLabels()
    {
        using var host = new AppHost();
        var (annotations, _, _) = Open(host);

        annotations.Items[0].OpenCommand.Execute(null);

        var reply = annotations.OpenNote!.Replies[0];
        Assert.True(reply.HasLabel);
        Assert.Equal("cross-reference", reply.Label);
    }

    /// <summary>Saving a new annotation clears an active search so the new card is visible.</summary>
    [Fact]
    public void Save_ClearsSearch()
    {
        using var host = new AppHost();
        var (annotations, _, _) = Open(host);
        annotations.SearchText = "guilt";

        annotations.Note = "something unrelated";
        annotations.SaveCommand.Execute(null);

        Assert.Equal("", annotations.SearchText);
        Assert.Equal(4, annotations.Items.Count);
    }
}
