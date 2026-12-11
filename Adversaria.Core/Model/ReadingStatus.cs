using System.Text.Json.Serialization;
using Adversaria.Core.Storage;

namespace Adversaria.Core.Model;

/// <summary>Where a book currently stands in the user's reading.</summary>
[JsonConverter(typeof(CamelCaseEnumConverter<ReadingStatus>))]
public enum ReadingStatus
{
    Planned,
    Reading,
    Finished,
    Abandoned,
}
