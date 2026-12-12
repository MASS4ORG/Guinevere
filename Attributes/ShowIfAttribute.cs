namespace MASS4.Attributes;

/// <summary>Shows a form member while the named boolean member or parameterless method returns true.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = true, Inherited = true)]
public sealed class ShowIfAttribute(string memberName) : ConditionAttribute(memberName);
