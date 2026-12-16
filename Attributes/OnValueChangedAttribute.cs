namespace MASS4.Attributes;

/// <summary>Invokes a named method of the same object after a successful write to this member.</summary>
/// <param name="methodName">An instance or static method, with no parameters or old and new value parameters.</param>
/// <param name="includeChildren">Whether edits of the value's child members also invoke the method.</param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, Inherited = true)]
public sealed class OnValueChangedAttribute(string methodName, bool includeChildren = false) : Attribute
{
    /// <summary>The method invoked after the member value changes.</summary>
    public string MethodName { get; } = string.IsNullOrWhiteSpace(methodName)
        ? throw new ArgumentException("A callback method name is required.", nameof(methodName))
        : methodName;

    /// <summary>The same method as <see cref="MethodName"/>, under Odin's name.</summary>
    public string Action => MethodName;

    /// <summary>
    /// Whether edits of nested child members, such as members of an inline object or entries of a collection, also
    /// invoke the method with the unchanged value as old and new value.
    /// </summary>
    public bool IncludeChildren { get; set; } = includeChildren;

    /// <summary>
    /// Whether the method also runs once when the form first builds the member for its owner. The form tracks this
    /// per owner object, so rebuilding the form every frame does not run it again; owners that are structs are skipped.
    /// </summary>
    public bool InvokeOnInitialize { get; set; }

    /// <summary>Accepted for source compatibility; the library has no undo system, so the host owns undo.</summary>
    public bool InvokeOnUndoRedo { get; set; } = true;
}
