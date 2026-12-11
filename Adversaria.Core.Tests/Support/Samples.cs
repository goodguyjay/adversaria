using System.IO.Compression;
using System.Text;
using Adversaria.Core.Model;
using Adversaria.Core.Storage;

namespace Adversaria.Core.Tests.Support;

/// <summary>Builders for realistic workspace content used across the persistence tests.</summary>
public static class Samples
{
    public const string BookId = "b_01h8x3n9k2";

    /// <summary>Returns deterministic pseudo-random bytes standing in for a WebP cover.</summary>
    public static byte[] FakeCover(int seed, int length = 4096)
    {
        var bytes = new byte[length];
        new Random(seed).NextBytes(bytes);
        return bytes;
    }

    /// <summary>Builds a workspace mirroring the example in FORMAT.md, plus state and a cover.</summary>
    public static Workspace FullWorkspace(TimeProvider? time = null)
    {
        var workspace = Workspace.CreateNew(time ?? new ManualTimeProvider());
        workspace.Library.Authors["fyodor-dostoevsky"] = new Author
        {
            Name = "Fyodor Dostoevsky",
            Nationality = "Russia",
        };
        workspace.Library.Books.Add(
            new Book
            {
                Id = BookId,
                Title = "Crime and Punishment",
                AuthorId = "fyodor-dostoevsky",
                OriginalLanguage = "russian",
                Edition = "Penguin Classics · trans. Constance Garnett",
                Styles = ["philosophical fiction", "existentialism"],
                Status = ReadingStatus.Finished,
                StartedAt = "2026-02",
                FinishedAt = "2026-03",
                Rating = 9,
                Annotations =
                [
                    new Annotation
                    {
                        Id = "a_01h8x3nak7",
                        Title = "Raskolnikov's rationalization",
                        Label = "insight",
                        Page = "82",
                        CreatedAt = new DateTime(2026, 10, 3, 0, 0, 0, DateTimeKind.Utc),
                        Note = "He rationalizes the crime before he even commits it.",
                        Quote = "",
                        Replies =
                        [
                            new Reply
                            {
                                Id = "r_01h8x3nb01",
                                Label = "cross-reference",
                                Text = "Ties into the Porfiry interrogation note too.",
                                CreatedAt = new DateTime(2026, 10, 4, 0, 0, 0, DateTimeKind.Utc),
                            },
                        ],
                    },
                ],
            }
        );
        workspace.Library.Books.Add(
            new Book
            {
                Id = "b_abandoned01",
                Title = "The Trial",
                AuthorId = "fyodor-dostoevsky",
                Status = ReadingStatus.Abandoned,
                StartedAt = "2026-05",
                AbandonedReason = "lost the thread",
            }
        );
        workspace.State.Theme = "developer-ide";
        workspace.State.AccentColor = "#5a9e8f";
        workspace.State.WindowState = WindowStateKind.Maximized;
        workspace.State.UserName = "Jay";
        workspace.State.SidebarCollapsed = true;
        workspace.State.SidebarWidth = 312;
        workspace.State.LastView = "graph";
        workspace.SetCover(BookId, FakeCover(1));
        return workspace;
    }

    /// <summary>Writes a zip with the given text entries, for crafting odd or hostile files.</summary>
    public static void WriteZip(string path, IReadOnlyDictionary<string, string> entries)
    {
        using var file = File.Create(path);
        using var zip = new ZipArchive(file, ZipArchiveMode.Create);
        foreach (var (name, content) in entries)
        {
            using var stream = zip.CreateEntry(name).Open();
            stream.Write(Encoding.UTF8.GetBytes(content));
        }
    }

    /// <summary>A minimal valid manifest JSON for crafted files.</summary>
    public static string ManifestJson(int formatVersion = 1) =>
        $$"""{ "formatVersion": {{formatVersion}}, "createdWith": "test", "createdAt": "2026-10-23T00:00:00Z", "modifiedAt": "2026-10-23T00:00:00Z" }""";

    /// <summary>Serializes a workspace's library for equality comparisons.</summary>
    public static string LibraryJson(Workspace workspace) =>
        Encoding.UTF8.GetString(WorkspaceJson.Serialize(workspace.Library));
}
