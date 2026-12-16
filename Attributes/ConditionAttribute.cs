namespace MASS4.Attributes;

/// <summary>Names a member or parameterless method that controls a form member.</summary>
public abstract class ConditionAttribute : Attribute
{
    /// <summary>Creates a condition that is met when the named member is true or not null.</summary>
    /// <param name="memberName">The field, property or parameterless method, instance or static, to evaluate.</param>
    /// <param name="animate">Whether the change should animate; the form currently applies it instantly.</param>
    protected ConditionAttribute(string memberName, bool animate = true)
    {
        MemberName = memberName;
        Animate = animate;
    }

    /// <summary>Creates a condition that is met when the named member equals or, for flags, contains a value.</summary>
    /// <param name="memberName">The field, property or parameterless method, instance or static, to evaluate.</param>
    /// <param name="optionalValue">The value to compare with; a <c>[Flags]</c> enum needs all its bits.</param>
    /// <param name="animate">Whether the change should animate; the form currently applies it instantly.</param>
    protected ConditionAttribute(string memberName, object? optionalValue, bool animate = true)
        : this(memberName, animate)
    {
        ExpectedValue = optionalValue;
        HasExpectedValue = true;
    }

    /// <summary>The member or method whose value controls presentation or editing.</summary>
    public string MemberName { get; }

    /// <summary>The value to compare with the condition member when an explicit value was supplied.</summary>
    public object? ExpectedValue { get; }

    /// <summary>Whether this condition compares its member against an explicit value.</summary>
    public bool HasExpectedValue { get; }

    /// <summary>
    /// Whether the change should animate, as in Odin. Accepted for source compatibility: Guinevere forms switch
    /// instantly, so the value has no visible effect.
    /// </summary>
    public bool Animate { get; set; }
}
