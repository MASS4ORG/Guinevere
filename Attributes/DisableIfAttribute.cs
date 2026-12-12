namespace MASS4.Attributes;

/// <summary>Disables editing while the named boolean member or parameterless method returns true.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = true, Inherited = true)]
public sealed class DisableIfAttribute(string memberName) : ConditionAttribute(memberName);
