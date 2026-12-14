namespace Autoformers;

/// <summary>Adds a file or folder picker alongside the field's normal editor.</summary>
sealed class PathDrawer : IAttributeDrawer
{
    internal static readonly PathDrawer Instance = new();
    static readonly ConditionalWeakTable<Gui, Dictionary<string, FileDialogState>> Dialogs = new();

    public void Draw(Gui gui, FormField field, Attribute attribute, string id, FormRenderContext context, Action next)
    {
        if (field.ValueType != typeof(string) || context.IsReadOnly(id, field, gui.Pass))
        {
            next();
            return;
        }

        var dialog = State(gui, id);
        if (dialog is null)
        {
            dialog = new FileDialogState();
            Dialogs.GetOrCreateValue(gui).Add(id, dialog);
        }

        using (gui.Node(-1, -1, $"{id}/path").ExpandWidth().Direction(Axis.Horizontal).Gap(4f).Enter())
        {
            using (gui.Node(-1, -1).ExpandWidth().Enter())
            {
                next();
            }

            using (gui.Node(72f, new FormStyle(gui).RowHeight).Enter())
            {
                if (FormControls.TextButton(gui, "Browse…", $"{id}/browse"))
                {
                    var mode = attribute is FolderPathAttribute ? FileDialogMode.SelectFolder : FileDialogMode.OpenFile;
                    var start = ResolveParent(field, attribute) ?? field.GetValue() as string;
                    var filter = attribute is FilePathAttribute filePath ? FileFilter(filePath, field) : null;
                    gui.Post(() => dialog.Open(Request(field, mode, start, filter, attribute)));
                }
            }
        }

        gui.FileDialog(dialog, id: $"{id}/dialog");
    }

    internal static FileDialogState? State(Gui gui, string id) =>
        Dialogs.GetOrCreateValue(gui).GetValueOrDefault(id);

    internal static FileDialogFilter? FileFilter(FilePathAttribute attribute, FormField? field = null)
    {
        var extensions = ResolvedExtensions(attribute, field);
        return extensions.Length == 0
            ? null
            : FileDialogFilter.Of(string.IsNullOrWhiteSpace(attribute.FilterLabel) ? "Files" : attribute.FilterLabel,
                extensions);
    }

    static string[] ResolvedExtensions(FilePathAttribute attribute, FormField? field)
    {
        if (attribute.ExtensionsMember is not { Length: > 0 } memberName || field is null)
        {
            return attribute.Extensions;
        }
        return MemberValue(field.Target, memberName) is string[] values
            ? new FilePathAttribute(values).Extensions
            : attribute.Extensions;
    }

    static object? MemberValue(object target, string memberName)
    {
        var member = target.GetType().GetMember(memberName, BindingFlags.Instance | BindingFlags.Public
            | BindingFlags.NonPublic).FirstOrDefault(static item => item is FieldInfo or PropertyInfo);
        return member switch
        {
            FieldInfo fieldInfo => fieldInfo.GetValue(target),
            PropertyInfo property when property.GetIndexParameters().Length == 0 => property.GetValue(target),
            _ => null,
        };
    }

    internal static FileDialogRequest Request(FormField field, FileDialogMode mode, string? start,
        FileDialogFilter? filter = null, Attribute? attribute = null) => new()
        {
            Mode = mode,
            StartPath = string.IsNullOrEmpty(start) ? null : start,
            Filters = filter is null ? [] : [filter],
            Validate = filter is null || mode != FileDialogMode.OpenFile
            ? null
            : path => filter.Matches(path)
                ? null
                : $"Choose a file with one of these extensions: {string.Join(", ", filter.Extensions)}.",
            OnComplete = path =>
            {
                if (path is not null && !field.IsReadOnly)
                {
                    field.SetValue(StorePath(path, field, attribute));
                }
            },
        };

    internal static string? ResolveParent(FormField field, Attribute attribute)
    {
        var reference = attribute switch
        {
            FilePathAttribute file => file.ParentFolder,
            FolderPathAttribute folder => folder.ParentFolder,
            _ => null,
        };
        if (string.IsNullOrWhiteSpace(reference))
        {
            return null;
        }
        if (reference[0] != '$')
        {
            return reference;
        }
        return MemberValue(field.Target, reference[1..]) as string;
    }

    static string StorePath(string path, FormField field, Attribute? attribute)
    {
        var (absolute, backslashes) = PathStyle(attribute);
        var parent = attribute is null ? null : ResolveParent(field, attribute);
        var stored = absolute || string.IsNullOrWhiteSpace(parent) ? path : Path.GetRelativePath(parent, path);
        return backslashes ? stored.Replace('/', '\\') : stored.Replace('\\', '/');
    }

    static (bool Absolute, bool Backslashes) PathStyle(Attribute? attribute) => attribute switch
    {
        FilePathAttribute file => (file.AbsolutePath, file.UseBackslashes),
        FolderPathAttribute folder => (folder.AbsolutePath, folder.UseBackslashes),
        _ => (true, false),
    };
}
