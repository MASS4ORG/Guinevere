namespace MASS4.Attributes;

/// <summary>Disables editing or running a form member or <c>[Button]</c> method when the condition matches.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method, AllowMultiple = true,
    Inherited = true)]
public sealed class DisableIfAttribute(string memberName) : ConditionAttribute(memberName)
{
    /// <summary>Disables the member when the named value equals the specified value.</summary>
    public DisableIfAttribute(string memberName, object? value) : this(memberName)
    {
        ExpectedValue = value;
        HasExpectedValue = true;
    }
}
