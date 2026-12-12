namespace MASS4.Attributes;

/// <summary>Allows editing while the named boolean member or parameterless method returns true.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = true, Inherited = true)]
public sealed class EnableIfAttribute(string memberName) : ConditionAttribute(memberName);
