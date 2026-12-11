using Adversaria.Core.Updates;

namespace Adversaria.Core.Tests.Updates;

public sealed class UpdateSourceTests
{
    /// <summary>The environment value beats the saved config value.</summary>
    [Fact]
    public void Resolve_PrefersEnvironment() =>
        Assert.Equal("C:/feed", UpdateSource.Resolve("C:/feed", "https://example.com"));

    /// <summary>A blank environment value falls back to the config value.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Resolve_FallsBackToConfig(string? env) =>
        Assert.Equal("https://example.com", UpdateSource.Resolve(env, " https://example.com "));

    /// <summary>With nothing configured there is no source.</summary>
    [Fact]
    public void Resolve_NothingConfigured_IsNull() => Assert.Null(UpdateSource.Resolve(null, "  "));

    /// <summary>Only github.com URLs are treated as GitHub repositories.</summary>
    [Theory]
    [InlineData("https://github.com/owner/adversaria", true)]
    [InlineData("https://GitHub.com/owner/adversaria", true)]
    [InlineData("https://example.com/updates", false)]
    [InlineData("C:\\releases", false)]
    [InlineData("/home/me/releases", false)]
    public void IsGitHub_RecognizesRepositoryUrls(string source, bool expected) =>
        Assert.Equal(expected, UpdateSource.IsGitHub(source));
}
