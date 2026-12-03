namespace MASS4.Attributes;

/// <summary>Adds a folder picker to a string field while retaining text editing.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class FolderPathAttribute : Attribute;
