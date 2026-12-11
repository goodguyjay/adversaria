namespace Adversaria.Core.Updates;

/// <summary>The outcome category of an update check.</summary>
public enum UpdateStatus
{
    /// <summary>The app was not installed by Velopack (e.g. run from source), so it cannot update.</summary>
    NotInstalled,

    /// <summary>No update feed is configured.</summary>
    NoSource,

    /// <summary>The installed version is the newest available.</summary>
    UpToDate,

    /// <summary>A newer version is available.</summary>
    Available,

    /// <summary>The check failed; see <see cref="UpdateCheckResult.Error"/>.</summary>
    Failed,
}

/// <summary>The result of one update check.</summary>
/// <param name="Status">What the check found.</param>
/// <param name="Version">The newer version when <see cref="UpdateStatus.Available"/>, otherwise null.</param>
/// <param name="Error">A short human-readable reason when <see cref="UpdateStatus.Failed"/>.</param>
public sealed record UpdateCheckResult(
    UpdateStatus Status,
    string? Version = null,
    string? Error = null
);

/// <summary>Checks for, downloads and applies application updates.</summary>
public interface IUpdateService
{
    /// <summary>The currently running version, or null when it cannot be determined.</summary>
    string? CurrentVersion { get; }

    /// <summary>Checks the configured feed for a newer version; never throws for feed problems.</summary>
    Task<UpdateCheckResult> CheckAsync(CancellationToken cancellation = default);

    /// <summary>Downloads the update found by the last successful <see cref="CheckAsync"/>.</summary>
    Task DownloadAsync(IProgress<int>? progress = null, CancellationToken cancellation = default);

    /// <summary>Exits the app, installs the downloaded update and starts the new version.</summary>
    void ApplyAndRestart();
}
