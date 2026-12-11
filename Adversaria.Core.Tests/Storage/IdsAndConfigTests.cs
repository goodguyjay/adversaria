using System.Text.RegularExpressions;
using Adversaria.Core.Storage;
using Adversaria.Core.Tests.Support;

namespace Adversaria.Core.Tests.Storage;

public sealed class IdsAndConfigTests
{
    /// <summary>Ids carry their kind prefix and a 10-character lowercase base-36 suffix.</summary>
    [Fact]
    public void Ids_HaveDocumentedShape()
    {
        Assert.Matches(new Regex("^b_[0-9a-z]{10}$"), Ids.NewBookId());
        Assert.Matches(new Regex("^a_[0-9a-z]{10}$"), Ids.NewAnnotationId());
        Assert.Matches(new Regex("^r_[0-9a-z]{10}$"), Ids.NewReplyId());
    }

    /// <summary>A thousand generated ids contain no duplicates.</summary>
    [Fact]
    public void Ids_AreUnique()
    {
        var ids = Enumerable.Range(0, 1000).Select(_ => Ids.NewBookId()).ToHashSet();

        Assert.Equal(1000, ids.Count);
    }

    /// <summary>Config survives a save and load.</summary>
    [Fact]
    public void AppConfig_RoundTrips()
    {
        using var dir = new TestDirectory();
        var store = new AppConfigStore(dir.Path);

        store.Save(new AppConfig { LastWorkspacePath = @"C:\books\mine.adversaria" });

        Assert.Equal(@"C:\books\mine.adversaria", store.Load().LastWorkspacePath);
    }

    /// <summary>A missing or corrupt config yields defaults instead of an exception.</summary>
    [Fact]
    public void AppConfig_MissingOrCorrupt_YieldsDefaults()
    {
        using var dir = new TestDirectory();
        var store = new AppConfigStore(dir.Path);

        Assert.Null(store.Load().LastWorkspacePath);

        File.WriteAllText(dir.File("config.json"), "{{{");

        Assert.Null(store.Load().LastWorkspacePath);
    }

    /// <summary>Saving creates the root folder when it does not exist yet.</summary>
    [Fact]
    public void AppConfig_Save_CreatesMissingFolder()
    {
        using var dir = new TestDirectory();
        var store = new AppConfigStore(Path.Combine(dir.Path, "nested", "deeper"));

        store.Save(new AppConfig { LastWorkspacePath = "x" });

        Assert.Equal("x", store.Load().LastWorkspacePath);
    }
}
