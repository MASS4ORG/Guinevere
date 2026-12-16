namespace MASS4.Attributes;

/// <summary>Hides a form member or <c>[Button]</c> method when the named condition matches.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method, AllowMultiple = true,
    Inherited = true)]
public sealed class HideIfAttribute : ConditionAttribute
{
    /// <summary>Hides the member while the named member is true or not null.</summary>
    /// <param name="condition">The field, property or parameterless method, instance or static, to evaluate.</param>
    /// <param name="animate">Whether the change should animate; the form currently applies it instantly.</param>
    public HideIfAttribute(string condition, bool animate = true) : base(condition, animate)
    {
    }

    /// <summary>Hides the member while the named member equals the value, or contains all its bits for flags.</summary>
    /// <param name="condition">The field, property or parameterless method, instance or static, to evaluate.</param>
    /// <param name="optionalValue">The value to compare with.</param>
    /// <param name="animate">Whether the change should animate; the form currently applies it instantly.</param>
    public HideIfAttribute(string condition, object? optionalValue, bool animate = true)
        : base(condition, optionalValue, animate)
    {
    }
}
