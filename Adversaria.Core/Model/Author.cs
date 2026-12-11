namespace Adversaria.Core.Model;

/// <summary>An author; nationality lives here so it is stored in exactly one place.</summary>
public sealed class Author
{
    public string Name { get; set; } = "";
    public string Nationality { get; set; } = "";
}
