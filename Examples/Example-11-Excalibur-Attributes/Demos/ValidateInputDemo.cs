using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Demonstrates a named boolean method receiving the current value without rejecting the edit.</summary>
public sealed class ValidateInputDemo
{
    /// <summary>Enter a valid TCP port to clear the localized validation message.</summary>
    [ValidateInput(nameof(IsPortValid), "Port must be between 1 and 65535.")]
    public int Port { get; set; } = 0;

    bool IsPortValid(int port) => port is > 0 and <= 65535;
}
