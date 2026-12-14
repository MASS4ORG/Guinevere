namespace MASS4.Attributes;

/// <summary>Names a member or parameterless method that controls a form member.</summary>
public abstract class ConditionAttribute(string memberName) : Attribute
{
    /// <summary>The member or method whose value controls presentation or editing.</summary>
    public string MemberName { get; } = memberName;

    /// <summary>The value to compare with the condition member when an explicit value was supplied.</summary>
    public object? ExpectedValue { get; protected init; }

    /// <summary>Whether this condition compares its member against an explicit value.</summary>
    public bool HasExpectedValue { get; protected init; }
}
