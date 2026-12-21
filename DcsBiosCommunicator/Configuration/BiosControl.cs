using System.Collections.Generic;
using System.Text.Json.Serialization;

// ReSharper disable UnusedMember.Global

namespace DcsBios.Communicator.Configuration;

// ReSharper disable once ClassNeverInstantiated.Global
public record BiosControl(
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("control_type")] string ControlType,
    [property: JsonPropertyName("identifier")] string Identifier,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("inputs")] List<BiosInput> Inputs,
    [property: JsonPropertyName("outputs")] List<BiosOutput> Outputs,
    [property: JsonPropertyName("deprecated")] DeprecatedAttribute? Deprecated,
    [property: JsonPropertyName("positions")] List<string>? Positions,
    [property: JsonPropertyName("color")] string? Color
);
