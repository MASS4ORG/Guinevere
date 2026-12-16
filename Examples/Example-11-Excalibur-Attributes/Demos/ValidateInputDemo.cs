using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Demonstrates validators with fixed and dynamic messages and severities; none rejects the edit.</summary>
public sealed class ValidateInputDemo
{
    /// <summary>Enter a valid TCP port to clear the error message.</summary>
    [ValidateInput(nameof(IsPortValid), "Port must be between 1 and 65535.")]
    public int Port { get; set; } = 0;

    /// <summary>A validator method chooses the message and severity: negative is an error, zero a warning.</summary>
    [ValidateInput(nameof(CheckVolume))]
    public int Volume { get; set; } = -1;

    /// <summary>The message is read from <see cref="Hint"/>, shown as a plain information row.</summary>
    [ValidateInput(nameof(IsNotEmpty), "$" + nameof(Hint), InfoBoxType.Info)]
    public string Notes { get; set; } = "";

    /// <summary>The text shown while <see cref="Notes"/> is empty.</summary>
    public string Hint => "Notes are optional but helpful.";

    bool IsPortValid(int port) => port is > 0 and <= 65535;

    bool IsNotEmpty(string value) => value.Length > 0;

    bool CheckVolume(int value, ref string message, ref InfoBoxType? messageType)
    {
        if (value < 0)
        {
            message = $"{value} is below zero.";
            return false;
        }

        if (value == 0)
        {
            message = "Zero is silent.";
            messageType = InfoBoxType.Warning;
            return false;
        }

        return true;
    }
}
