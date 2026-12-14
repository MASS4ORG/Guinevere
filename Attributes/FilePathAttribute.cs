using System.Linq;

namespace MASS4.Attributes;

/// <summary>Adds a filtered file picker to a string field while retaining manual text editing.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class FilePathAttribute : Attribute
{
    /// <summary>Creates an unrestricted file picker.</summary>
    public FilePathAttribute() : this([]) { }

    /// <summary>Creates a file picker that accepts the specified extensions.</summary>
    /// <param name="extensions">Accepted file extensions, with or without a leading dot.</param>
    public FilePathAttribute(params string[] extensions) => Extensions = Normalize(extensions);

    /// <summary>The accepted extensions, normalized with a leading dot and compared without case sensitivity.</summary>
    public string[] Extensions { get; }

    /// <summary>Names a string-array member that supplies the accepted extensions for each owner.</summary>
    public string? ExtensionsMember { get; set; }

    /// <summary>The filter name shown when a dialog offers more than one filter.</summary>
    public string FilterLabel { get; set; } = "Files";

    /// <summary>The folder used to resolve relative selections, or a <c>$Member</c> reference.</summary>
    public string? ParentFolder { get; set; }

    /// <summary>Whether the stored path is absolute; defaults to preserve absolute dialog results.</summary>
    public bool AbsolutePath { get; set; } = true;

    /// <summary>Whether the selected file must exist according to the host file provider.</summary>
    public bool RequireExistingPath { get; set; }

    /// <summary>Whether stored paths use backslashes instead of the default forward slashes.</summary>
    public bool UseBackslashes { get; set; }

    static string[] Normalize(string[] extensions)
    {
        ArgumentNullException.ThrowIfNull(extensions);
        return [.. extensions.Select(static extension =>
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(extension);
            var trimmed = extension.Trim();
            if (trimmed.IndexOfAny(['/', '\\', '*', '?']) >= 0)
            {
                throw new ArgumentException("File extensions must be simple extensions, not paths or wildcard patterns.",
                    nameof(extensions));
            }

            var normalized = trimmed.StartsWith('.') ? trimmed : $".{trimmed}";
            if (normalized.Length == 1 || normalized.AsSpan(1).Contains('.'))
            {
                throw new ArgumentException("A file extension must contain one leading dot and a nonempty suffix.",
                    nameof(extensions));
            }

            return normalized;
        }).Distinct(StringComparer.OrdinalIgnoreCase)];
    }
}
