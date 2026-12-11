using Adversaria.Core.Tests.Support;
using Adversaria.Core.Updates;
using Velopack.Locators;

namespace Adversaria.Core.Tests.Updates;

public sealed class VelopackUpdateServiceTests
{
    /// <summary>The release-index file name Velopack reads for the current OS's default channel.</summary>
    private static string IndexName =>
        $"releases.{(OperatingSystem.IsWindows() ? "win" : "linux")}.json";

    /// <summary>Writes a one-asset local release feed.</summary>
    private static void WriteFeed(TestDirectory feed, string version)
    {
        var json = $$"""
            {"Assets":[{"PackageId":"Test.App","Version":"{{version}}","Type":"Full",
            "FileName":"Test.App-{{version}}-full.nupkg","SHA1":"0000000000000000000000000000000000000000",
            "SHA256":"0000000000000000000000000000000000000000000000000000000000000000","Size":1}]}
            """;
        File.WriteAllText(feed.File(IndexName), json);
    }

    /// <summary>Builds a service that behaves as if version <paramref name="installed"/> is installed.</summary>
    private static VelopackUpdateService Installed(TestDirectory feed, string installed)
    {
        var locator = new TestVelopackLocator("Test.App", installed, feed.Path, null!);
        return new VelopackUpdateService(feed.Path, locator);
    }

    /// <summary>Without a feed the service reports that no source is configured.</summary>
    [Fact]
    public async Task Check_WithoutSource_ReportsNoSource()
    {
        var service = new VelopackUpdateService(null);

        Assert.Equal(UpdateStatus.NoSource, (await service.CheckAsync()).Status);
        Assert.Null(service.CurrentVersion);
    }

    /// <summary>A copy not installed by Velopack (like this test process) cannot update.</summary>
    [Fact]
    public async Task Check_WhenNotInstalled_ReportsNotInstalled()
    {
        using var feed = new TestDirectory();

        var result = await new VelopackUpdateService(feed.Path).CheckAsync();

        Assert.Equal(UpdateStatus.NotInstalled, result.Status);
    }

    /// <summary>A newer release in the feed is reported with its version.</summary>
    [Fact]
    public async Task Check_NewerReleaseInFeed_IsAvailable()
    {
        using var feed = new TestDirectory();
        WriteFeed(feed, "1.1.0");

        var result = await Installed(feed, "1.0.0").CheckAsync();

        Assert.Equal(UpdateStatus.Available, result.Status);
        Assert.Equal("1.1.0", result.Version);
    }

    /// <summary>When the feed has nothing newer the app is up to date.</summary>
    [Fact]
    public async Task Check_SameVersionInFeed_IsUpToDate()
    {
        using var feed = new TestDirectory();
        WriteFeed(feed, "1.0.0");

        Assert.Equal(UpdateStatus.UpToDate, (await Installed(feed, "1.0.0").CheckAsync()).Status);
    }

    /// <summary>A broken feed is reported as a failure rather than thrown.</summary>
    [Fact]
    public async Task Check_MalformedFeed_ReportsFailure()
    {
        using var feed = new TestDirectory();
        File.WriteAllText(feed.File(IndexName), "not json");

        var result = await Installed(feed, "1.0.0").CheckAsync();

        Assert.Equal(UpdateStatus.Failed, result.Status);
        Assert.False(string.IsNullOrEmpty(result.Error));
    }

    /// <summary>Downloading or applying before a check has found an update is a programming error.</summary>
    [Fact]
    public async Task DownloadAndApply_WithoutPendingUpdate_Throw()
    {
        using var feed = new TestDirectory();
        var service = Installed(feed, "1.0.0");

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DownloadAsync());
        Assert.Throws<InvalidOperationException>(() => service.ApplyAndRestart());
    }
}
