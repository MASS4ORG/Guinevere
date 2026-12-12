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
                    var start = field.GetValue() as string;
                    var filter = attribute is FilePathAttribute filePath ? FileFilter(filePath) : null;
                    gui.Post(() => dialog.Open(Request(field, mode, start, filter)));
                }
            }
        }

        gui.FileDialog(dialog, id: $"{id}/dialog");
    }

    internal static FileDialogState? State(Gui gui, string id) =>
        Dialogs.GetOrCreateValue(gui).GetValueOrDefault(id);

    internal static FileDialogFilter? FileFilter(FilePathAttribute attribute) => attribute.Extensions.Length == 0
        ? null
        : FileDialogFilter.Of(string.IsNullOrWhiteSpace(attribute.FilterLabel) ? "Files" : attribute.FilterLabel,
            attribute.Extensions);

    internal static FileDialogRequest Request(FormField field, FileDialogMode mode, string? start,
        FileDialogFilter? filter = null) => new()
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
                    field.SetValue(path);
                }
            },
        };
}
