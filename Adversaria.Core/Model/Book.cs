namespace Adversaria.Core.Model;

/// <summary>A book in the library together with its reading status and annotations.</summary>
public sealed class Book
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string AuthorId { get; set; } = "";
    public string OriginalLanguage { get; set; } = "";
    public string Edition { get; set; } = "";
    public List<string> Styles { get; set; } = [];
    public ReadingStatus Status { get; set; } = ReadingStatus.Planned;

    /// <summary>Month-granularity <c>yyyy-MM</c> string, or null.</summary>
    public string? StartedAt { get; set; }

    /// <summary>Month-granularity <c>yyyy-MM</c> string, or null.</summary>
    public string? FinishedAt { get; set; }

    /// <summary>Only meaningful when <see cref="Status"/> is abandoned; otherwise null.</summary>
    public string? AbandonedReason { get; set; }

    /// <summary>0 to 10, or null when unrated.</summary>
    public int? Rating { get; set; }

    public List<Annotation> Annotations { get; set; } = [];
}
