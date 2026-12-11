namespace Adversaria.Core.Updates;

/// <summary>Decides where updates are fetched from.</summary>
public static class UpdateSource
{
    /// <summary>The environment variable that overrides the configured update feed.</summary>
    public const string EnvironmentVariable = "ADVERSARIA_UPDATE_SOURCE";

    /// <summary>
    /// Picks the update feed: the environment value wins over the saved config value, so a local
    /// test feed can be tried without touching saved settings. Returns null when neither is set.
    /// </summary>
    public static string? Resolve(string? environmentValue, string? configValue)
    {
        var env = environmentValue?.Trim();
        if (!string.IsNullOrEmpty(env))
            return env;

        var config = configValue?.Trim();
        return string.IsNullOrEmpty(config) ? null : config;
    }

    /// <summary>Reads the feed override from the process environment.</summary>
    public static string? FromEnvironment() =>
        Environment.GetEnvironmentVariable(EnvironmentVariable);

    /// <summary>True when the feed is a GitHub repository URL rather than a plain folder or web feed.</summary>
    public static bool IsGitHub(string source) =>
        Uri.TryCreate(source, UriKind.Absolute, out var uri)
        && uri.Scheme is "http" or "https"
        && uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase);
}
