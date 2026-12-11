using System.Text.Json.Serialization;
using Adversaria.Core.Storage;

namespace Adversaria.Core.Model;

/// <summary>The persisted window state; deliberately has no position or size.</summary>
[JsonConverter(typeof(TolerantEnumConverter<WindowStateKind>))]
public enum WindowStateKind
{
    Normal,
    Maximized,
    FullScreen,
}
