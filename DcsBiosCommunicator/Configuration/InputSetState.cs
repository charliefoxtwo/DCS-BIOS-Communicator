using System.Text.Json.Serialization;

namespace DcsBios.Communicator.Configuration;

public record InputSetState : BiosInput
{
    public const string Interface = "set_state";

    [JsonPropertyName("max_value")]
    public int MaxValue { get; set; }
}
