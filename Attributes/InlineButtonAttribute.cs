namespace MASS4.Attributes;

/// <summary>Adds a button beside a field that invokes a parameterless instance method on its owner.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = true, Inherited = true)]
public sealed class InlineButtonAttribute(string actionName, string? label = null) : Attribute
{
    /// <summary>The name of the instance method to invoke.</summary>
    public string ActionName { get; } = actionName;

    /// <summary>The button label, or null to use the humanized action name.</summary>
    public string? Label { get; } = label;

    /// <summary>The optional icon shown on the button.</summary>
    public string? Icon { get; set; }
}
