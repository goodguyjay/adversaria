using System.Text.Json;

namespace Adversaria.Core.Storage;

/// <summary>The shared serializer options for every JSON entry in a workspace.</summary>
public static class WorkspaceJson
{
    public static JsonSerializerOptions Options { get; } =
        new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <summary>Serializes a value to UTF-8 JSON bytes.</summary>
    public static byte[] Serialize<T>(T value) =>
        JsonSerializer.SerializeToUtf8Bytes(value, Options);

    /// <summary>Deserializes UTF-8 JSON bytes, throwing when the payload is null or invalid.</summary>
    public static T Deserialize<T>(ReadOnlySpan<byte> json) =>
        JsonSerializer.Deserialize<T>(json, Options)
        ?? throw new JsonException($"Expected a {typeof(T).Name} object but found null.");
}
