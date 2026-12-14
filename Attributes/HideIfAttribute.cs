namespace MASS4.Attributes;

/// <summary>Hides a form member when the named condition matches.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = true, Inherited = true)]
public sealed class HideIfAttribute(string memberName) : ConditionAttribute(memberName)
{
    /// <summary>Hides the member when the named value equals the specified value.</summary>
    public HideIfAttribute(string memberName, object? value) : this(memberName)
    {
        ExpectedValue = value;
        HasExpectedValue = true;
    }
}
