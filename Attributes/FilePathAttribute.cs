namespace MASS4.Attributes;

/// <summary>Adds a file picker to a string field while retaining text editing.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class FilePathAttribute : Attribute;
