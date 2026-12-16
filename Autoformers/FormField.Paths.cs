namespace Autoformers;

/// <summary>Checks that a path-valued field names an existing file or folder, resolving relative paths against an optional parent.</summary>
public sealed partial class FormField
{
    void BindPathValidation(MemberMetadata metadata, object target, FormOptions options)
    {
        BindPathValidation(metadata.GetAttribute<FilePathAttribute>(), metadata.GetAttribute<FolderPathAttribute>());
    }

    internal void BindPathValidation(FilePathAttribute? file, FolderPathAttribute? folder)
    {
        var target = Target;
        var options = Options;
        if (!RequiresExistingPath(file, folder))
        {
            return;
        }

        var parent = file?.ParentFolder ?? folder?.ParentFolder;
        var isFolder = folder?.RequireExistingPath == true;
        AddValidator((_, value) => ExistingPath(value, target, parent, isFolder, options),
            $"{Label} must exist", "RequireExistingPath", ValidationSeverity.Error);
    }

    static bool RequiresExistingPath(FilePathAttribute? file, FolderPathAttribute? folder) =>
        file?.RequireExistingPath == true || folder?.RequireExistingPath == true;

    static bool ExistingPath(object? value, object target, string? parent, bool isFolder, FormOptions options)
    {
        if (value is not string { Length: > 0 } path)
        {
            return false;
        }
        var current = ResolvePathParent(target, parent) ?? Environment.CurrentDirectory;
        var candidate = Path.IsPathRooted(path) ? path : Path.Combine(current, path);
        return options.PathExists?.Invoke(candidate, isFolder)
            ?? (isFolder ? Directory.Exists(candidate) : File.Exists(candidate));
    }

    static string? ResolvePathParent(object target, string? parent)
    {
        if (string.IsNullOrWhiteSpace(parent))
        {
            return null;
        }
        if (parent[0] != '$')
        {
            return parent;
        }
        var member = target.GetType().GetMember(parent[1..], BindingFlags.Instance | BindingFlags.Public
            | BindingFlags.NonPublic).FirstOrDefault(static item => item is FieldInfo or PropertyInfo);
        return member switch
        {
            FieldInfo field => field.GetValue(target) as string,
            PropertyInfo property when property.GetIndexParameters().Length == 0 => property.GetValue(target) as string,
            _ => null,
        };
    }
}
