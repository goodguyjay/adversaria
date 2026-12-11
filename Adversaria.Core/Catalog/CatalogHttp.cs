using System.Net;
using System.Text.Json;

namespace Adversaria.Core.Catalog;

/// <summary>Shared HTTP/JSON plumbing for the catalog clients.</summary>
internal static class CatalogHttp
{
    /// <summary>
    /// Performs a GET and parses the JSON body, converting every failure (network, timeout,
    /// non-success status, malformed JSON) into a <see cref="CatalogException"/> named after the source.
    /// </summary>
    public static async Task<JsonDocument> GetJsonAsync(
        HttpClient http,
        Uri uri,
        string source,
        CancellationToken cancellation,
        string? rateLimitMessage = null
    )
    {
        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync(uri, cancellation).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new CatalogException($"couldn't reach {source}", ex);
        }
        catch (TaskCanceledException ex) when (!cancellation.IsCancellationRequested)
        {
            throw new CatalogException($"{source} took too long to answer", ex);
        }

        using (response)
        {
            if (
                rateLimitMessage is not null
                && response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.Forbidden
            )
            {
                throw new CatalogException(rateLimitMessage);
            }

            if (!response.IsSuccessStatusCode)
                throw new CatalogException(
                    $"{source} answered with status {(int)response.StatusCode}"
                );

            try
            {
                await using var stream = await response
                    .Content.ReadAsStreamAsync(cancellation)
                    .ConfigureAwait(false);
                return await JsonDocument
                    .ParseAsync(stream, cancellationToken: cancellation)
                    .ConfigureAwait(false);
            }
            catch (JsonException ex)
            {
                throw new CatalogException($"{source} sent an unreadable answer", ex);
            }
        }
    }

    /// <summary>Returns a string property, or an empty string when absent or not a string.</summary>
    public static string Str(this JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    /// <summary>Returns the string items of an array property (empty when absent).</summary>
    public static IEnumerable<string> Strs(this JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Array
            ? value
                .EnumerateArray()
                .Where(v => v.ValueKind == JsonValueKind.String)
                .Select(v => v.GetString() ?? "")
                .Where(s => s.Length > 0)
            : [];

    /// <summary>Returns an array property's elements (empty when absent).</summary>
    public static IEnumerable<JsonElement> Items(this JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
            : [];

    /// <summary>Returns the integer items of an array property (empty when absent).</summary>
    public static IEnumerable<int> Ints(this JsonElement element, string name) =>
        element
            .Items(name)
            .Where(v => v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out _))
            .Select(v => v.GetInt32());

    /// <summary>Returns an object property, or an undefined element when absent.</summary>
    public static JsonElement Obj(this JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
            ? value
            : default;

    /// <summary>Returns an integer property when present and numeric.</summary>
    public static long? Num(this JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt64(out var number)
            ? number
            : null;

    /// <summary>Returns the first four-digit year found in a free-form date string.</summary>
    public static int? YearOf(string date)
    {
        for (var i = 0; i + 4 <= date.Length; i++)
        {
            if (
                date.AsSpan(i, 4).ToString() is var chunk
                && chunk.All(char.IsAsciiDigit)
                && int.TryParse(chunk, out var year)
                && year is >= 1000 and <= 2999
            )
            {
                return year;
            }
        }

        return null;
    }
}
