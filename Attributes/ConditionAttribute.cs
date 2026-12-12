namespace MASS4.Attributes;

/// <summary>Names a boolean member or parameterless method that controls a form member.</summary>
public abstract class ConditionAttribute(string memberName) : Attribute
{
    /// <summary>The boolean member or method whose value controls presentation or editing.</summary>
    public string MemberName { get; } = memberName;
}
