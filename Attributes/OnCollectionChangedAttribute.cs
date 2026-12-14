namespace MASS4.Attributes;

/// <summary>Invokes named instance methods when a collection member changes through its form.</summary>
/// <param name="methodName">The method invoked after a change.</param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, Inherited = true)]
public sealed class OnCollectionChangedAttribute(string methodName) : Attribute
{
    /// <summary>Creates callbacks invoked before and after a collection edit.</summary>
    public OnCollectionChangedAttribute(string before, string after) : this(after) =>
        Before = string.IsNullOrWhiteSpace(before)
            ? throw new ArgumentException("A callback method name is required.", nameof(before)) : before;

    /// <summary>The optional method invoked before the collection changes.</summary>
    public string? Before { get; }

    /// <summary>The method invoked after the collection changes.</summary>
    public string MethodName { get; } = string.IsNullOrWhiteSpace(methodName)
        ? throw new ArgumentException("A callback method name is required.", nameof(methodName))
        : methodName;
}
