using System.Text;
using Adversaria.Core.Storage;
using Adversaria.Core.Tests.Support;

namespace Adversaria.Core.Tests.Storage;

public sealed class AtomicFileTests
{
    /// <summary>Writes a UTF-8 string into a stream.</summary>
    private static void WriteText(Stream stream, string text) =>
        stream.Write(Encoding.UTF8.GetBytes(text));

    /// <summary>A write creates the file and a second write replaces its content.</summary>
    [Fact]
    public void Write_CreatesThenReplacesFile()
    {
        using var dir = new TestDirectory();
        var path = dir.File("a.bin");

        AtomicFile.Write(path, s => WriteText(s, "one"));
        AtomicFile.Write(path, s => WriteText(s, "two"));

        Assert.Equal("two", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(dir.Path));
    }

    /// <summary>A failure halfway through leaves the real file untouched and no temp file behind.</summary>
    [Fact]
    public void Write_FailureMidWrite_KeepsOriginalAndCleansUp()
    {
        using var dir = new TestDirectory();
        var path = dir.File("a.bin");
        AtomicFile.Write(path, s => WriteText(s, "original"));

        Assert.Throws<InvalidOperationException>(() =>
            AtomicFile.Write(
                path,
                s =>
                {
                    WriteText(s, "half of the new con");
                    throw new InvalidOperationException("simulated crash");
                }
            )
        );

        Assert.Equal("original", File.ReadAllText(path));
        Assert.Equal([path], Directory.GetFiles(dir.Path));
    }

    /// <summary>While writing, the real file is still the old one and the temp sits beside it.</summary>
    [Fact]
    public void Write_UsesTempFileInSameDirectoryUntilTheMove()
    {
        using var dir = new TestDirectory();
        var path = dir.File("a.bin");
        AtomicFile.Write(path, s => WriteText(s, "original"));
        string? realDuringWrite = null;
        string[] filesDuringWrite = [];

        AtomicFile.Write(
            path,
            s =>
            {
                WriteText(s, "new");
                s.Flush();
                realDuringWrite = File.ReadAllText(path);
                filesDuringWrite = Directory.GetFiles(dir.Path);
            }
        );

        Assert.Equal("original", realDuringWrite);
        Assert.Equal(2, filesDuringWrite.Length);
        Assert.Contains(filesDuringWrite, f => f != path && f.EndsWith(".tmp"));
        Assert.Equal("new", File.ReadAllText(path));
    }

    /// <summary>Stale temp files for the target are removed, other files are left alone.</summary>
    [Fact]
    public void DeleteStaleTempFiles_RemovesOnlyMatchingTempFiles()
    {
        using var dir = new TestDirectory();
        var path = dir.File("lib.adversaria");
        File.WriteAllText(path, "real");
        var stale = dir.File(".lib.adversaria.0123456789abcdef.tmp");
        var other = dir.File(".other.adversaria.0123456789abcdef.tmp");
        File.WriteAllText(stale, "partial");
        File.WriteAllText(other, "someone else's");

        AtomicFile.DeleteStaleTempFiles(path);

        Assert.False(File.Exists(stale));
        Assert.True(File.Exists(other));
        Assert.True(File.Exists(path));
    }
}
