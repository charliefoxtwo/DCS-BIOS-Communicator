using System.Text.Json.Serialization;

namespace DcsBios.Communicator.Configuration;

public record OutputInteger : BiosOutput
{
    public static string OutputType => "integer";

    [JsonPropertyName("mask")]
    public ushort Mask { get; set; }

    [JsonPropertyName("max_value")]
    public ushort MaxValue { get; set; }

    [JsonPropertyName("shift_by")]
    public byte ShiftBy { get; set; }
}
