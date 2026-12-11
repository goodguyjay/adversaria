namespace Adversaria.Core.Tests;

public sealed class FileSizeTests
{
    /// <summary>Sizes scale through the units with at most one decimal below 100.</summary>
    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(512, "512 B")]
    [InlineData(1024, "1 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(145_408, "142 KB")]
    [InlineData(1_468_006, "1.4 MB")]
    [InlineData(5_368_709_120, "5 GB")]
    [InlineData(-5, "0 B")]
    public void Format_ScalesUnits(long bytes, string expected)
    {
        Assert.Equal(expected, FileSize.Format(bytes));
    }
}
