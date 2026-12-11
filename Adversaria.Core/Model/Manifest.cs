using Adversaria.Core.Storage;

namespace Adversaria.Core.Model;

/// <summary>The contents of <c>manifest.json</c>: format identification and timestamps.</summary>
public sealed class Manifest
{
    public int FormatVersion { get; set; } = WorkspaceFormat.CurrentFormatVersion;
    public string CreatedWith { get; set; } = WorkspaceFormat.CreatedWith;
    public DateTime CreatedAt { get; set; }
    public DateTime ModifiedAt { get; set; }
}
