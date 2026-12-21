using System.Text.Json.Serialization;

namespace DcsBios.Communicator.Configuration;

// ReSharper disable once ClassNeverInstantiated.Global
public record DeprecatedAttribute(
    [property: JsonPropertyName("since")] string? Since = null,
    [property: JsonPropertyName("description")] string? Description = null,
    [property: JsonPropertyName("use_instead")] string? UseInstead = null
);
