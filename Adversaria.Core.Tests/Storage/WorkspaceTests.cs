using System.IO.Compression;
using System.Text;
using Adversaria.Core.Model;
using Adversaria.Core.Storage;
using Adversaria.Core.Tests.Support;

namespace Adversaria.Core.Tests.Storage;

public sealed class WorkspaceTests
{
    /// <summary>Everything written to disk comes back exactly the same after reopening.</summary>
    [Fact]
    public void RoundTrip_PreservesLibraryStateManifestAndCovers()
    {
        using var dir = new TestDirectory();
        var path = dir.File("lib.adversaria");
        var original = Samples.FullWorkspace();
        original.SaveTo(path);

        var reopened = Workspace.Open(path);

        Assert.Equal(Samples.LibraryJson(original), Samples.LibraryJson(reopened));
        Assert.Equal(
            WorkspaceJson.Serialize(original.State),
            WorkspaceJson.Serialize(reopened.State)
        );
        Assert.Equal(original.Manifest.CreatedAt, reopened.Manifest.CreatedAt);
        Assert.Equal(original.Manifest.FormatVersion, reopened.Manifest.FormatVersion);
        Assert.Equal(Samples.FakeCover(1), reopened.GetCover(Samples.BookId));
        Assert.Equal(WindowStateKind.Maximized, reopened.State.WindowState);
        Assert.Equal(312, reopened.State.SidebarWidth);
        Assert.Equal(ReadingStatus.Finished, reopened.Library.Books[0].Status);
        Assert.Null(reopened.Library.Books[0].AbandonedReason);
        Assert.Equal("lost the thread", reopened.Library.Books[1].AbandonedReason);
    }

    /// <summary>A freshly created workspace is a valid, empty file.</summary>
    [Fact]
    public void Create_WritesAnOpenableEmptyWorkspace()
    {
        using var dir = new TestDirectory();
        var path = dir.File("new.adversaria");

        Workspace.Create(path);
        var reopened = Workspace.Open(path);

        Assert.Empty(reopened.Library.Books);
        Assert.Empty(reopened.Library.Authors);
        Assert.Empty(reopened.CoverIds);
        Assert.Equal("modern-dark", reopened.State.Theme);
    }

    /// <summary>Saving bumps modifiedAt but never createdAt.</summary>
    [Fact]
    public void Save_UpdatesModifiedAtOnly()
    {
        using var dir = new TestDirectory();
        var path = dir.File("lib.adversaria");
        var clock = new ManualTimeProvider();
        var workspace = Workspace.Create(path, clock);
        var created = workspace.Manifest.CreatedAt;

        clock.Advance(TimeSpan.FromHours(3));
        workspace.Save();
        var reopened = Workspace.Open(path);

        Assert.Equal(created, reopened.Manifest.CreatedAt);
        Assert.Equal(created.AddHours(3), reopened.Manifest.ModifiedAt);
    }

    /// <summary>The zip contains exactly the documented entries and nothing else.</summary>
    [Fact]
    public void Save_WritesExactlyTheDocumentedLayout()
    {
        using var dir = new TestDirectory();
        var path = dir.File("lib.adversaria");
        Samples.FullWorkspace().SaveTo(path);

        using var zip = ZipFile.OpenRead(path);

        Assert.Equal(
            ["covers/b_01h8x3n9k2.webp", "library.json", "manifest.json", "state.json"],
            zip.Entries.Select(e => e.FullName).Order().ToArray()
        );
    }

    /// <summary>Covers are stored uncompressed while JSON entries are actually compressed.</summary>
    [Fact]
    public void Save_StoresCoversAndCompressesJson()
    {
        using var dir = new TestDirectory();
        var path = dir.File("lib.adversaria");
        var workspace = Samples.FullWorkspace();
        for (var i = 0; i < 300; i++)
        {
            workspace.Library.Books.Add(
                new Book { Id = $"b_{i:D10}", Title = "A rather repetitive title " + i }
            );
        }
        workspace.SaveTo(path);

        using var zip = ZipFile.OpenRead(path);
        var cover = zip.GetEntry("covers/b_01h8x3n9k2.webp")!;
        var library = zip.GetEntry("library.json")!;

        Assert.Equal(cover.Length, cover.CompressedLength);
        Assert.True(library.CompressedLength < library.Length / 2);
    }

    /// <summary>JSON keys are camelCase, enums are lowercase names and nulls are kept.</summary>
    [Fact]
    public void Save_WritesLibraryJsonInDocumentedShape()
    {
        using var dir = new TestDirectory();
        var path = dir.File("lib.adversaria");
        Samples.FullWorkspace().SaveTo(path);

        using var zip = ZipFile.OpenRead(path);
        using var reader = new StreamReader(zip.GetEntry("library.json")!.Open());
        var json = reader.ReadToEnd();

        Assert.Contains("\"authorId\": \"fyodor-dostoevsky\"", json);
        Assert.Contains("\"status\": \"finished\"", json);
        Assert.Contains("\"abandonedReason\": null", json);
        Assert.Contains("\"startedAt\": \"2026-02\"", json);
    }

    /// <summary>Covers nobody touched this session survive saves without ever being loaded.</summary>
    [Fact]
    public void Save_CarriesUntouchedCoversOverFromThePreviousFile()
    {
        using var dir = new TestDirectory();
        var path = dir.File("lib.adversaria");
        var first = Samples.FullWorkspace();
        first.SetCover("b_abandoned01", Samples.FakeCover(2));
        first.SaveTo(path);

        var second = Workspace.Open(path);
        second.Library.Books.Add(new Book { Id = "b_new", Title = "New" });
        second.Save();
        var third = Workspace.Open(path);

        Assert.Equal(Samples.FakeCover(1), third.GetCover(Samples.BookId));
        Assert.Equal(Samples.FakeCover(2), third.GetCover("b_abandoned01"));
        Assert.Equal(3, third.Library.Books.Count);
    }

    /// <summary>Replacing and removing covers is reflected in the saved file.</summary>
    [Fact]
    public void SetAndRemoveCover_AreReflectedAfterSaving()
    {
        using var dir = new TestDirectory();
        var path = dir.File("lib.adversaria");
        var workspace = Samples.FullWorkspace();
        workspace.SetCover("b_abandoned01", Samples.FakeCover(2));
        workspace.SaveTo(path);

        var reopened = Workspace.Open(path);
        reopened.SetCover(Samples.BookId, Samples.FakeCover(3));
        Assert.True(reopened.RemoveCover("b_abandoned01"));
        reopened.Save();
        var final = Workspace.Open(path);

        Assert.Equal(Samples.FakeCover(3), final.GetCover(Samples.BookId));
        Assert.False(final.HasCover("b_abandoned01"));
        Assert.Null(final.GetCover("b_abandoned01"));
    }

    /// <summary>Cover ids that could escape the covers folder are rejected.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("../evil")]
    [InlineData("a/b")]
    [InlineData("a b")]
    public void SetCover_RejectsUnsafeIds(string id)
    {
        var workspace = Workspace.CreateNew();

        Assert.Throws<ArgumentException>(() => workspace.SetCover(id, [1, 2, 3]));
    }

    /// <summary>Saving without a path is a programming error for a never-saved workspace.</summary>
    [Fact]
    public void Save_WithoutPath_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => Workspace.CreateNew().Save());
    }

    /// <summary>A file claiming a newer format version is rejected before parsing anything else.</summary>
    [Fact]
    public void Open_NewerFormatVersion_ThrowsWithoutParsingLibrary()
    {
        using var dir = new TestDirectory();
        var path = dir.File("future.adversaria");
        Samples.WriteZip(
            path,
            new Dictionary<string, string>
            {
                ["manifest.json"] = Samples.ManifestJson(formatVersion: 99),
                ["library.json"] = "this is not json",
            }
        );

        var ex = Assert.Throws<WorkspaceFormatException>(() => Workspace.Open(path));

        Assert.Contains("99", ex.Message);
    }

    /// <summary>Missing mandatory entries and corrupt files surface as format exceptions.</summary>
    [Fact]
    public void Open_BrokenFiles_ThrowWorkspaceFormatException()
    {
        using var dir = new TestDirectory();
        var notZip = dir.File("notzip.adversaria");
        File.WriteAllText(notZip, "definitely not a zip");
        var noManifest = dir.File("nomanifest.adversaria");
        Samples.WriteZip(noManifest, new Dictionary<string, string> { ["library.json"] = "{}" });
        var noLibrary = dir.File("nolibrary.adversaria");
        Samples.WriteZip(
            noLibrary,
            new Dictionary<string, string> { ["manifest.json"] = Samples.ManifestJson() }
        );
        var badLibrary = dir.File("badlibrary.adversaria");
        Samples.WriteZip(
            badLibrary,
            new Dictionary<string, string>
            {
                ["manifest.json"] = Samples.ManifestJson(),
                ["library.json"] = "{ \"books\": [",
            }
        );

        Assert.Throws<WorkspaceFormatException>(() => Workspace.Open(notZip));
        Assert.Throws<WorkspaceFormatException>(() => Workspace.Open(noManifest));
        Assert.Throws<WorkspaceFormatException>(() => Workspace.Open(noLibrary));
        Assert.Throws<WorkspaceFormatException>(() => Workspace.Open(badLibrary));
    }

    /// <summary>Unknown state fields are ignored and unknown values fall back to defaults.</summary>
    [Fact]
    public void Open_StateWithUnknownFieldsAndValues_FillsDefaults()
    {
        using var dir = new TestDirectory();
        var path = dir.File("odd.adversaria");
        Samples.WriteZip(
            path,
            new Dictionary<string, string>
            {
                ["manifest.json"] = Samples.ManifestJson(),
                ["library.json"] = "{}",
                ["state.json"] =
                    """{ "schemaVersion": 7, "theme": "liquid-glass", "windowState": "Sideways", "futureField": { "x": 1 } }""",
            }
        );

        var workspace = Workspace.Open(path);

        Assert.Equal("liquid-glass", workspace.State.Theme);
        Assert.Equal(WindowStateKind.Normal, workspace.State.WindowState);
        Assert.Equal("#cf8a5f", workspace.State.AccentColor);
        Assert.Equal("library", workspace.State.LastView);
        Assert.Equal(240, workspace.State.SidebarWidth);
    }

    /// <summary>A missing or corrupt state.json never blocks opening the library.</summary>
    [Fact]
    public void Open_MissingOrCorruptState_UsesDefaults()
    {
        using var dir = new TestDirectory();
        var missing = dir.File("missing.adversaria");
        Samples.WriteZip(
            missing,
            new Dictionary<string, string>
            {
                ["manifest.json"] = Samples.ManifestJson(),
                ["library.json"] = "{}",
            }
        );
        var corrupt = dir.File("corrupt.adversaria");
        Samples.WriteZip(
            corrupt,
            new Dictionary<string, string>
            {
                ["manifest.json"] = Samples.ManifestJson(),
                ["library.json"] = "{}",
                ["state.json"] = "{{{",
            }
        );

        Assert.Equal("modern-dark", Workspace.Open(missing).State.Theme);
        Assert.Equal("modern-dark", Workspace.Open(corrupt).State.Theme);
    }

    /// <summary>A temp file left by a killed save is ignored and cleaned up on the next open.</summary>
    [Fact]
    public void Open_AfterKilledSave_ReadsRealFileAndRemovesLeftoverTemp()
    {
        using var dir = new TestDirectory();
        var path = dir.File("lib.adversaria");
        Samples.FullWorkspace().SaveTo(path);
        var realBytes = File.ReadAllBytes(path);
        var leftover = dir.File(".lib.adversaria.deadbeefdeadbeefdeadbeefdeadbeef.tmp");
        File.WriteAllBytes(leftover, realBytes[..(realBytes.Length / 2)]);

        var workspace = Workspace.Open(path);

        Assert.Equal(2, workspace.Library.Books.Count);
        Assert.False(File.Exists(leftover));
        Assert.Equal(realBytes, File.ReadAllBytes(path));
    }

    /// <summary>
    /// A save that dies after the JSON entries are already written (here because a copied cover
    /// has vanished from the source file) must leave the real file byte-for-byte untouched.
    /// </summary>
    [Fact]
    public void Save_FailingMidWrite_NeverCorruptsTheRealFile()
    {
        using var dir = new TestDirectory();
        var path = dir.File("lib.adversaria");
        Samples.FullWorkspace().SaveTo(path);
        var workspace = Workspace.Open(path);
        workspace.Library.Books.Add(new Book { Id = "b_new", Title = "New" });

        var other = Workspace.CreateNew();
        other.SaveTo(path);
        var bytesOnDisk = File.ReadAllBytes(path);

        Assert.Throws<InvalidOperationException>(() => workspace.Save());

        Assert.Equal(bytesOnDisk, File.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(dir.Path));
        Assert.Empty(Workspace.Open(path).Library.Books);
    }

    /// <summary>JSON strings with non-ASCII text survive a round trip.</summary>
    [Fact]
    public void RoundTrip_PreservesNonAsciiText()
    {
        using var dir = new TestDirectory();
        var path = dir.File("lib.adversaria");
        var workspace = Workspace.CreateNew();
        workspace.Library.Authors["x"] = new Author
        {
            Name = "Clarice Lispector",
            Nationality = "Brasil",
        };
        workspace.Library.Books.Add(
            new Book { Id = "b_1", Title = "A Hora da Estrela — “the hour” ção" }
        );
        workspace.SaveTo(path);

        var reopened = Workspace.Open(path);

        Assert.Equal("A Hora da Estrela — “the hour” ção", reopened.Library.Books[0].Title);
    }
}
