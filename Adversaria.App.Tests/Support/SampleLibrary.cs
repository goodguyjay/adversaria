using Adversaria.Core.Model;
using Adversaria.Core.Storage;
using SkiaSharp;

namespace Adversaria.App.Tests.Support;

/// <summary>The ten books of the Main wireframe, as a workspace fixture.</summary>
public static class SampleLibrary
{
    /// <summary>Fills a workspace with the wireframe's authors and books.</summary>
    public static void Fill(Workspace workspace)
    {
        Author(workspace, "fyodor-dostoevsky", "Fyodor Dostoevsky", "Russia");
        Author(workspace, "milan-kundera", "Milan Kundera", "Czechoslovakia");
        Author(workspace, "albert-camus", "Albert Camus", "France");
        Author(workspace, "hermann-hesse", "Hermann Hesse", "Germany");
        Author(workspace, "kazuo-ishiguro", "Kazuo Ishiguro", "Japan");
        Author(workspace, "haruki-murakami", "Haruki Murakami", "Japan");
        Author(workspace, "franz-kafka", "Franz Kafka", "Czechoslovakia");
        Author(workspace, "friedrich-nietzsche", "Friedrich Nietzsche", "Germany");
        Author(workspace, "amor-towles", "Amor Towles", "United States");

        Book(
            workspace,
            "b_crime",
            "Crime and Punishment",
            "fyodor-dostoevsky",
            ReadingStatus.Finished,
            "philosophical fiction",
            "existentialism"
        );
        Book(
            workspace,
            "b_lightness",
            "The Unbearable Lightness of Being",
            "milan-kundera",
            ReadingStatus.Reading,
            "existentialism"
        );
        Book(
            workspace,
            "b_stranger",
            "The Stranger",
            "albert-camus",
            ReadingStatus.Finished,
            "absurdism"
        );
        Book(
            workspace,
            "b_siddhartha",
            "Siddhartha",
            "hermann-hesse",
            ReadingStatus.Planned,
            "philosophical fiction"
        );
        Book(
            workspace,
            "b_neverletmego",
            "Never Let Me Go",
            "kazuo-ishiguro",
            ReadingStatus.Planned,
            "speculative fiction"
        );
        Book(
            workspace,
            "b_norwegian",
            "Norwegian Wood",
            "haruki-murakami",
            ReadingStatus.Abandoned,
            "literary fiction"
        );
        Book(
            workspace,
            "b_trial",
            "The Trial",
            "franz-kafka",
            ReadingStatus.Abandoned,
            "absurdism"
        );
        Book(
            workspace,
            "b_genealogy",
            "On the Genealogy of Morals",
            "friedrich-nietzsche",
            ReadingStatus.Finished,
            "philosophy"
        );
        Book(
            workspace,
            "b_whitenights",
            "White Nights",
            "fyodor-dostoevsky",
            ReadingStatus.Finished,
            "novella"
        );
        Book(
            workspace,
            "b_gentleman",
            "A Gentleman in Moscow",
            "amor-towles",
            ReadingStatus.Planned,
            "historical fiction"
        );
    }

    /// <summary>Registers an author.</summary>
    private static void Author(Workspace w, string id, string name, string nationality) =>
        w.Library.Authors[id] = new Author { Name = name, Nationality = nationality };

    /// <summary>Adds a book with the given styles.</summary>
    private static void Book(
        Workspace w,
        string id,
        string title,
        string authorId,
        ReadingStatus status,
        params string[] styles
    ) =>
        w.Library.Books.Add(
            new Book
            {
                Id = id,
                Title = title,
                AuthorId = authorId,
                Status = status,
                Styles = [.. styles],
                StartedAt = BookStatusRulesShows(status) ? "2026-02" : null,
                FinishedAt = status == ReadingStatus.Finished ? "2026-03" : null,
                AbandonedReason = status == ReadingStatus.Abandoned ? "lost interest" : null,
            }
        );

    /// <summary>Whether the status carries a start date.</summary>
    private static bool BookStatusRulesShows(ReadingStatus status) =>
        BookStatusRules.ShowsStarted(status);

    /// <summary>Encodes a small gradient image as WebP, standing in for a fetched cover.</summary>
    public static byte[] WebpCover(int width = 200, int height = 300, byte tint = 90)
    {
        using var bitmap = new SKBitmap(width, height);
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
            bitmap.SetPixel(
                x,
                y,
                new SKColor((byte)(tint + x * 100 / width), (byte)(60 + y * 100 / height), 140)
            );

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Webp, 80);
        return data.ToArray();
    }
}
