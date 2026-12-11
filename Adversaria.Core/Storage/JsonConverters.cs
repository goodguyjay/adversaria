using System.Text.Json;
using System.Text.Json.Serialization;

namespace Adversaria.Core.Storage;

/// <summary>Serializes an enum as its camelCase name (e.g. <c>"planned"</c>).</summary>
public sealed class CamelCaseEnumConverter<T> : JsonStringEnumConverter<T>
    where T : struct, Enum
{
    /// <summary>Creates the converter with camelCase names and no numeric values.</summary>
    public CamelCaseEnumConverter()
        : base(JsonNamingPolicy.CamelCase, allowIntegerValues: false) { }
}

/// <summary>
/// Serializes an enum as its PascalCase name and reads unrecognized values as the default
/// value, so a newer file never makes an older reader fail on a non-critical field.
/// </summary>
public sealed class TolerantEnumConverter<T> : JsonConverter<T>
    where T : struct, Enum
{
    /// <summary>Reads a string into the enum, falling back to the default on anything unknown.</summary>
    public override T Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        if (
            reader.TokenType == JsonTokenType.String
            && Enum.TryParse<T>(reader.GetString(), ignoreCase: true, out var value)
            && Enum.IsDefined(value)
        )
        {
            return value;
        }

        reader.Skip();
        return default;
    }

    /// <summary>Writes the enum as its name.</summary>
    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}
