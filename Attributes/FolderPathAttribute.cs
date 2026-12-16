namespace MASS4.Attributes;

/// <summary>Adds a folder picker to a string field while retaining text editing.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class FolderPathAttribute : Attribute
{
    /// <summary>The folder used to resolve relative selections, or a <c>$Member</c> reference.</summary>
    public string? ParentFolder { get; set; }

    /// <summary>Whether the stored path is absolute; defaults to preserve absolute dialog results.</summary>
    public bool AbsolutePath { get; set; } = true;

    /// <summary>Whether the selected folder must exist according to the host file provider.</summary>
    public bool RequireExistingPath { get; set; }

    /// <summary>Whether stored paths use backslashes instead of the default forward slashes.</summary>
    public bool UseBackslashes { get; set; }
}
