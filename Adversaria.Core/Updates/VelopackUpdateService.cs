using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace Adversaria.Core.Updates;

/// <summary>An <see cref="IUpdateService"/> backed by Velopack's <see cref="UpdateManager"/>.</summary>
public sealed class VelopackUpdateService : IUpdateService
{
    private readonly UpdateManager? _manager;
    private readonly bool _hasSource;
    private UpdateInfo? _pending;

    /// <summary>
    /// Creates the service for <paramref name="source"/>: a GitHub repository URL, a web feed URL or
    /// a local folder. A null source leaves updates disabled. The locator is only
    /// overridden by tests, to simulate an installed app.
    /// </summary>
    public VelopackUpdateService(string? source, IVelopackLocator? locator = null)
    {
        if (string.IsNullOrWhiteSpace(source))
            return;

        _hasSource = true;
        try
        {
            _manager = UpdateSource.IsGitHub(source)
                ? new UpdateManager(new GithubSource(source, null, false), null, locator)
                : new UpdateManager(source, null, locator);
        }
        catch (InvalidOperationException)
        {
            // No Velopack locator exists (the app never ran VelopackApp), so it cannot be installed.
            _manager = null;
        }
    }

    /// <summary>The installed version, or null when the app was not installed by Velopack.</summary>
    public string? CurrentVersion => _manager?.CurrentVersion?.ToString();

    /// <summary>Checks the feed for a newer version and remembers it for <see cref="DownloadAsync"/>.</summary>
    public async Task<UpdateCheckResult> CheckAsync(CancellationToken cancellation = default)
    {
        if (!_hasSource)
            return new UpdateCheckResult(UpdateStatus.NoSource);
        if (_manager is not { IsInstalled: true })
            return new UpdateCheckResult(UpdateStatus.NotInstalled);

        try
        {
            _pending = await _manager.CheckForUpdatesAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new UpdateCheckResult(UpdateStatus.Failed, Error: ex.Message);
        }

        return _pending is null
            ? new UpdateCheckResult(UpdateStatus.UpToDate)
            : new UpdateCheckResult(
                UpdateStatus.Available,
                _pending.TargetFullRelease.Version.ToString()
            );
    }

    /// <summary>Downloads the update found by the last check.</summary>
    public async Task DownloadAsync(
        IProgress<int>? progress = null,
        CancellationToken cancellation = default
    )
    {
        if (_manager is null || _pending is null)
            throw new InvalidOperationException("no update has been found to download");

        await _manager
            .DownloadUpdatesAsync(_pending, progress is null ? null : progress.Report, cancellation)
            .ConfigureAwait(false);
    }

    /// <summary>Exits the app and applies the downloaded update, then relaunches.</summary>
    public void ApplyAndRestart()
    {
        if (_manager is null || _pending is null)
            throw new InvalidOperationException("no update has been downloaded");

        _manager.ApplyUpdatesAndRestart(_pending.TargetFullRelease);
    }
}
