namespace Adversaria.Core.Storage;

/// <summary>Constants describing the <c>.adversaria</c> zip layout.</summary>
public static class WorkspaceFormat
{
    public const int CurrentFormatVersion = 1;
    public const string CreatedWith = "adversaria 0.1.0";
    public const string Extension = ".adversaria";

    public const string ManifestEntry = "manifest.json";
    public const string LibraryEntry = "library.json";
    public const string StateEntry = "state.json";
    public const string CoversPrefix = "covers/";
    public const string CoverExtension = ".webp";
}
