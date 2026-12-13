namespace MASS4.Attributes;

/// <summary>Invokes a named instance method after a collection member changes through its form.</summary>
/// <param name="methodName">An instance method on the same object with no parameters or one collection change parameter.</param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, Inherited = true)]
public sealed class OnCollectionChangedAttribute(string methodName) : Attribute
{
    /// <summary>The method invoked after the collection changes.</summary>
    public string MethodName { get; } = string.IsNullOrWhiteSpace(methodName)
        ? throw new ArgumentException("A callback method name is required.", nameof(methodName))
        : methodName;
}
