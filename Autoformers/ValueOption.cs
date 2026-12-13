namespace Autoformers;

/// <summary>A typed dropdown choice with a display label and the value written to its field.</summary>
/// <param name="Label">The display text for the option.</param>
/// <param name="Value">The field value written when selected.</param>
/// <typeparam name="T">The field value type.</typeparam>
[PublicAPI]
public readonly record struct ValueOption<T>(string Label, T Value) : IFormValueOption
{
    object? IFormValueOption.Value => Value;
}

/// <summary>Exposes the label and boxed value of a typed dropdown option.</summary>
[PublicAPI]
public interface IFormValueOption
{
    /// <summary>The visible, searchable choice label.</summary>
    string Label { get; }
    /// <summary>The typed value assigned when this choice is selected.</summary>
    object? Value { get; }
}

readonly record struct FormValueOption(string Label, object? Value);
