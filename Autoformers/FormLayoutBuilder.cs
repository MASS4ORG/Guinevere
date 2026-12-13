namespace Autoformers;

static class FormLayout
{
    internal static IReadOnlyList<FormLayoutItem> Build(IReadOnlyList<FormField> fields,
        IReadOnlyList<Button>? buttons = null)
    {
        var roots = new List<Entry>();
        for (var index = 0; index < fields.Count; index++)
        {
            AddField(roots, fields[index], index);
        }

        if (buttons is not null)
        {
            AddButtons(roots, buttons, fields.Count);
        }

        return Freeze(roots);
    }

    static void AddField(List<Entry> roots, FormField field, int index)
    {
        var siblings = roots;
        foreach (var group in Groups(field))
        {
            var entry = FindOrAddGroup(siblings, group.Kind, group.Name, group.Expanded, index);
            siblings = entry.Group!.Items;
        }

        siblings.Add(new Entry(field));
    }

    static void AddButtons(List<Entry> roots, IReadOnlyList<Button> buttons, int fieldCount)
    {
        for (var buttonIndex = 0; buttonIndex < buttons.Count; buttonIndex++)
        {
            var button = buttons[buttonIndex];
            if (button.GroupName is null)
            {
                roots.Add(new Entry(button));
                continue;
            }

            FindOrAddGroup(roots, FormGroupKind.Button, button.GroupName, true, fieldCount + buttonIndex)
                .Group!.Items.Add(new Entry(button));
        }
    }

    static Entry FindOrAddGroup(List<Entry> siblings, FormGroupKind kind, string name, bool expanded, int index)
    {
        var entry = siblings.FirstOrDefault(candidate => candidate.Group is { } current
            && current.Kind == kind && current.Name == name);
        if (entry is not null)
        {
            return entry;
        }

        entry = new Entry(new GroupBuilder(kind, name, expanded, index));
        siblings.Add(entry);
        return entry;
    }

    static IReadOnlyList<(FormGroupKind Kind, string Name, bool Expanded)> Groups(FormField field)
    {
        var groups = new List<(FormGroupKind, string, bool)>();
        if (field.Metadata is null)
        {
            return groups;
        }

        foreach (var attribute in field.Metadata.Attributes)
        {
            if (Group(attribute) is { } group)
            {
                groups.Add(group);
            }
        }

        return groups;
    }

    static (FormGroupKind Kind, string Name, bool Expanded)? Group(Attribute attribute) =>
        GroupCore(attribute) ?? GroupAdditional(attribute);

    static (FormGroupKind Kind, string Name, bool Expanded)? GroupCore(Attribute attribute) => attribute switch
    {
        BoxGroupAttribute box => Box(box),
        FoldoutGroupAttribute foldout => Foldout(foldout),
        TabGroupAttribute tab => Tab(tab),
        HorizontalGroupAttribute horizontal => Horizontal(horizontal),
        VerticalGroupAttribute vertical => Vertical(vertical),
        _ => null
    };

    static (FormGroupKind Kind, string Name, bool Expanded)? GroupAdditional(Attribute attribute) => attribute switch
    {
        ColumnGroupAttribute column => Column(column),
        TitleGroupAttribute title => Title(title),
        ToggleGroupAttribute toggle => Toggle(toggle),
        ButtonGroupAttribute button => ButtonGroup(button),
        _ => null
    };

    static (FormGroupKind, string, bool) Box(BoxGroupAttribute group) => (FormGroupKind.Box, group.Name, true);
    static (FormGroupKind, string, bool) Foldout(FoldoutGroupAttribute group) =>
        (FormGroupKind.Foldout, group.Name, group.Expanded);
    static (FormGroupKind, string, bool) Tab(TabGroupAttribute group) =>
        (FormGroupKind.Tab, TabName(group.Name), true);
    static (FormGroupKind, string, bool) Horizontal(HorizontalGroupAttribute group) =>
        (FormGroupKind.Horizontal, group.Name, true);
    static (FormGroupKind, string, bool) Vertical(VerticalGroupAttribute group) =>
        (FormGroupKind.Vertical, group.Name, true);
    static (FormGroupKind, string, bool) Column(ColumnGroupAttribute group) =>
        (FormGroupKind.Column, group.Name, true);
    static (FormGroupKind, string, bool) Title(TitleGroupAttribute group) =>
        (FormGroupKind.Title, group.Name, true);
    static (FormGroupKind, string, bool) Toggle(ToggleGroupAttribute group) =>
        (FormGroupKind.Toggle, group.Name, true);
    static (FormGroupKind, string, bool) ButtonGroup(ButtonGroupAttribute group) =>
        (FormGroupKind.Button, group.Name, true);

    static string TabName(string name)
    {
        var parts = name.Split('/', 2);
        return parts[0] + "/" + (parts.Length == 2 ? parts[1] : "Default");
    }

    static IReadOnlyList<FormLayoutItem> Freeze(List<Entry> entries) => entries.Select(static entry =>
        entry.Group is { } group
            ? new FormLayoutItem(null, new FormGroup(group.Kind, group.Name, group.Expanded, group.FirstFieldIndex,
                Freeze(group.Items)))
            : entry.Field is { } field ? new FormLayoutItem(field, null)
            : new FormLayoutItem(null, null) { Button = entry.Button }).ToArray();

    sealed class Entry(FormField? field)
    {
        internal FormField? Field { get; } = field;
        internal Button? Button { get; private init; }
        internal GroupBuilder? Group { get; } = null;

        internal Entry(GroupBuilder group) : this((FormField?)null) => Group = group;
        internal Entry(Button button) : this((FormField?)null) => Button = button;
    }

    sealed class GroupBuilder(FormGroupKind kind, string name, bool expanded, int firstFieldIndex)
    {
        internal FormGroupKind Kind { get; } = kind;
        internal string Name { get; } = name;
        internal bool Expanded { get; } = expanded;
        internal int FirstFieldIndex { get; } = firstFieldIndex;
        internal List<Entry> Items { get; } = [];
    }
}
