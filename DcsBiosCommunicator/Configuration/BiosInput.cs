using System.Text.Json.Serialization;

namespace DcsBios.Communicator.Configuration;

[JsonPolymorphic(
    TypeDiscriminatorPropertyName = "interface",
    IgnoreUnrecognizedTypeDiscriminators = true
)]
[JsonDerivedType(typeof(InputFixedStep), "fixed_step")]
[JsonDerivedType(typeof(InputSetState), "set_state")]
[JsonDerivedType(typeof(InputAction), "action")]
[JsonDerivedType(typeof(InputVariableStep), "variable_step")]
[JsonDerivedType(typeof(InputSetString), "set_string")]
public record BiosInput;
