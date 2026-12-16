namespace MASS4.Attributes;

/// <summary>
/// Orders an inspector member, or a <c>[Button]</c> method, before or after members with the default order (zero).
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method,
    Inherited = true)]
public sealed class SetOrderAttribute(int priority) : Attribute
{
    /// <summary>Lower priorities appear first; equal priorities retain reflection order.</summary>
    public int Priority { get; } = priority;
}
