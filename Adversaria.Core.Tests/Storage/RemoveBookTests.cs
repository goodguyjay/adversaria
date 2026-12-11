using System.IO.Compression;
using Adversaria.Core.Model;
using Adversaria.Core.Storage;
using Adversaria.Core.Tests.Support;

namespace Adversaria.Core.Tests.Storage;

public sealed class RemoveBookTests
{
    /// <summary>Removing a book takes its annotations with it and reports success.</summary>
    [Fact]
    public void RemoveBook_DeletesTheBookAndItsAnnotations()
    {
        var workspace = Samples.FullWorkspace();

        var removed = workspace.RemoveBook(Samples.BookId);

        Assert.True(removed);
        Assert.DoesNotContain(workspace.Library.Books, b => b.Id == Samples.BookId);
        Assert.Single(workspace.Library.Books);
    }

    /// <summary>An unknown id changes nothing.</summary>
    [Fact]
    public void RemoveBook_UnknownId_ChangesNothing()
    {
        var workspace = Samples.FullWorkspace();

        Assert.False(workspace.RemoveBook("b_missing"));

        Assert.Equal(2, workspace.Library.Books.Count);
        Assert.Single(workspace.Library.Authors);
    }

    /// <summary>The author stays while another book still refers to them, and goes with their last book.</summary>
    [Fact]
    public void RemoveBook_KeepsSharedAuthorsAndDropsOrphans()
    {
        var workspace = Samples.FullWorkspace();

        workspace.RemoveBook(Samples.BookId);
        Assert.True(workspace.Library.Authors.ContainsKey("fyodor-dostoevsky"));

        workspace.RemoveBook("b_abandoned01");
        Assert.Empty(workspace.Library.Authors);
        Assert.Empty(workspace.Library.Books);
    }

    /// <summary>The cover entry disappears from the saved file, other covers survive.</summary>
    [Fact]
    public void RemoveBook_DropsTheCoverFromTheSavedFile()
    {
        using var dir = new TestDirectory();
        var path = dir.File("lib.adversaria");
        var workspace = Samples.FullWorkspace();
        workspace.SetCover("b_abandoned01", Samples.FakeCover(2));
        workspace.SaveTo(path);

        var reopened = Workspace.Open(path);
        reopened.RemoveBook(Samples.BookId);
        reopened.Save();

        using var zip = ZipFile.OpenRead(path);
        Assert.Equal(
            ["covers/b_abandoned01.webp", "library.json", "manifest.json", "state.json"],
            zip.Entries.Select(e => e.FullName).Order().ToArray()
        );
        var final = Workspace.Open(path);
        Assert.False(final.HasCover(Samples.BookId));
        Assert.Equal(Samples.FakeCover(2), final.GetCover("b_abandoned01"));
        Assert.Single(final.Library.Books);
    }
}
