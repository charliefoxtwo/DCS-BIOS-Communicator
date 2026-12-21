using System.Text.Json.Serialization;

// ReSharper disable UnusedMember.Global

namespace DcsBios.Communicator.Configuration;

[JsonPolymorphic(
    TypeDiscriminatorPropertyName = "type",
    IgnoreUnrecognizedTypeDiscriminators = true
)]
[JsonDerivedType(typeof(OutputInteger), "integer")]
[JsonDerivedType(typeof(OutputString), "string")]
public record BiosOutput
{
    [JsonPropertyName("address")]
    public ushort Address { get; set; }

    [JsonPropertyName("suffix")]
    public string Suffix { get; set; } = null!;
}
