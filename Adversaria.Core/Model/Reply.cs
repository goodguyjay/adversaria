namespace Adversaria.Core.Model;

/// <summary>A note on an annotation. Replies are one level deep and cannot have replies.</summary>
public sealed class Reply
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
