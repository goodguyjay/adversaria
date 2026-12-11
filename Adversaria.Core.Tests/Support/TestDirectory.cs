namespace Adversaria.Core.Tests.Support;

/// <summary>A uniquely named temp directory that is deleted when disposed.</summary>
public sealed class TestDirectory : IDisposable
{
    /// <summary>Creates the directory immediately.</summary>
    public TestDirectory()
    {
        Path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "adversaria-tests",
            Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    /// <summary>Returns a path for a file inside the directory.</summary>
    public string File(string name) => System.IO.Path.Combine(Path, name);

    /// <summary>Deletes the directory and everything in it.</summary>
    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException) { }
    }
}
