namespace MASS4.Attributes;

/// <summary>Shows a form member or <c>[Button]</c> method when the named condition matches.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method, AllowMultiple = true,
    Inherited = true)]
public sealed class ShowIfAttribute(string memberName) : ConditionAttribute(memberName)
{
    /// <summary>Shows the member when the named value equals the specified value.</summary>
    public ShowIfAttribute(string memberName, object? value) : this(memberName)
    {
        ExpectedValue = value;
        HasExpectedValue = true;
    }
}
