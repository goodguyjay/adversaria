using System.Text.Json;

namespace Adversaria.Core.Storage;

/// <summary>Non-portable, per-machine app settings; deliberately not stored in a workspace.</summary>
public sealed class AppConfig
{
    public string? LastWorkspacePath { get; set; }

    /// <summary>Optional personal Google Books API key; per machine, never stored in a workspace.</summary>
    public string? GoogleBooksApiKey { get; set; }

    /// <summary>Optional update feed (a folder path or an http(s)/GitHub URL); per machine.</summary>
    public string? UpdateSource { get; set; }
}

/// <summary>Where the app keeps its per-machine files.</summary>
public static class AppPaths
{
    /// <summary>The app's folder under the OS local-application-data location.</summary>
    public static string DefaultRoot =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Adversaria"
        );

    /// <summary>The folder holding session snapshots under an app root.</summary>
    public static string SnapshotsRoot(string root) => Path.Combine(root, "snapshots");
}

/// <summary>Loads and atomically saves <see cref="AppConfig"/> as <c>config.json</c> under a root.</summary>
public sealed class AppConfigStore
{
    private readonly string _path;

    /// <summary>Creates a store whose config file lives directly under <paramref name="root"/>.</summary>
    public AppConfigStore(string root) => _path = Path.Combine(root, "config.json");

    /// <summary>Returns the saved config, or defaults when it is missing or unreadable.</summary>
    public AppConfig Load()
    {
        try
        {
            return WorkspaceJson.Deserialize<AppConfig>(File.ReadAllBytes(_path));
        }
        catch (Exception ex)
            when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new AppConfig();
        }
    }

    /// <summary>Saves the config atomically.</summary>
    public void Save(AppConfig config) =>
        AtomicFile.Write(_path, stream => stream.Write(WorkspaceJson.Serialize(config)));
}
