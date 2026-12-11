namespace Adversaria.Core.Model;

/// <summary>
/// A note and/or quote attached to a book. <see cref="Note"/> and <see cref="Quote"/> are
/// independent and use an empty string, never null, when absent.
/// </summary>
public sealed class Annotation
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Label { get; set; } = "";
    public string Page { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public string Note { get; set; } = "";
    public string Quote { get; set; } = "";
    public List<Reply> Replies { get; set; } = [];
}
