namespace MASS4.Attributes;

/// <summary>Invokes a named instance method after a successful write to this member.</summary>
/// <param name="methodName">A parameterless instance method on the same object.</param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, Inherited = true)]
public sealed class OnValueChangedAttribute(string methodName) : Attribute
{
    /// <summary>The method invoked after the member value changes.</summary>
    public string MethodName { get; } = string.IsNullOrWhiteSpace(methodName)
        ? throw new ArgumentException("A callback method name is required.", nameof(methodName))
        : methodName;
}
