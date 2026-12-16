namespace MASS4.Attributes;

/// <summary>Allows editing or running a form member or <c>[Button]</c> method when the condition matches.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method, AllowMultiple = true,
    Inherited = true)]
public sealed class EnableIfAttribute(string memberName) : ConditionAttribute(memberName)
{
    /// <summary>Enables the member when the named value equals the specified value.</summary>
    public EnableIfAttribute(string memberName, object? value) : this(memberName)
    {
        ExpectedValue = value;
        HasExpectedValue = true;
    }
}
