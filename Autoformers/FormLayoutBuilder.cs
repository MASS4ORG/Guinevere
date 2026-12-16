namespace Autoformers;

static class FormLayout
{
    /// <summary>A group as one attribute or declaration describes it; NaN <paramref name="Order"/> anchors it at
    /// its first member.</summary>
    internal readonly record struct GroupSpec(FormGroupKind Kind, string Name, bool Expanded, FormGroupStyle Style,
        float Order = float.NaN);

    internal static IReadOnlyList<FormLayoutItem> Build(IReadOnlyList<FormField> fields,
        IReadOnlyList<Button>? buttons = null)
    {
        var roots = new List<Entry>();
        var declarations = Declarations(fields, buttons);
        for (var index = 0; index < fields.Count; index++)
        {
            AddField(roots, fields[index], index, declarations);
        }

        if (buttons is not null)
        {
            AddButtons(roots, buttons, fields.Count, declarations);
        }

        return Freeze(roots);
    }

    static void AddField(List<Entry> roots, FormField field, int index,
        IReadOnlyDictionary<string, GroupSpec> declarations)
    {
        var siblings = roots;
        var priority = field.Metadata?.Priority ?? 0;
        foreach (var group in ExpandAll(Groups(field), declarations))
        {
            var entry = FindOrAddGroup(siblings, group, index, priority);
            siblings = entry.Group!.Items;
        }

        siblings.Add(new Entry(field) { Key = priority });
    }

    static void AddButtons(List<Entry> roots, IReadOnlyList<Button> buttons, int fieldCount,
        IReadOnlyDictionary<string, GroupSpec> declarations)
    {
        for (var buttonIndex = 0; buttonIndex < buttons.Count; buttonIndex++)
        {
            AddButton(roots, buttons[buttonIndex], fieldCount + buttonIndex, declarations);
        }
    }

    static void AddButton(List<Entry> roots, Button button, int index,
        IReadOnlyDictionary<string, GroupSpec> declarations)
    {
        var siblings = roots;
        foreach (var group in ButtonGroups(button, declarations))
        {
            siblings = FindOrAddGroup(siblings, group, index, 0).Group!.Items;
        }
        siblings.Add(new Entry(button));
    }

    /// <summary>The groups a button sits in: its group attributes, or else one button group named by its name.</summary>
    static IReadOnlyList<GroupSpec> ButtonGroups(Button button, IReadOnlyDictionary<string, GroupSpec> declarations)
    {
        var groups = ExpandAll(button.GroupAttributes.Select(Group)
            .Where(static group => group is not null).Select(static group => group!.Value), declarations).ToArray();
        if (groups.Length > 0 || button.GroupName is null)
        {
            return groups;
        }

        return Expand(new GroupSpec(FormGroupKind.Button, button.GroupName, true, FormGroupStyle.Default), declarations);
    }

    static IEnumerable<GroupSpec> ExpandAll(IEnumerable<GroupSpec> groups,
        IReadOnlyDictionary<string, GroupSpec> declarations)
    {
        string? previousPath = null;
        foreach (var group in groups)
        {
            var skip = previousPath is not null && group.Kind != FormGroupKind.Tab
                && group.Name.StartsWith(previousPath + "/", StringComparison.Ordinal)
                ? previousPath.Count(static ch => ch == '/') + 1
                : 0;
            foreach (var part in Expand(group, declarations).Skip(skip))
            {
                yield return part;
            }
            previousPath = group.Kind == FormGroupKind.Tab ? null : group.Name;
        }
    }

    /// <summary>The first declaration of each named path; unnamed groups have no path and declare nothing.</summary>
    static Dictionary<string, GroupSpec> Declarations(IReadOnlyList<FormField> fields, IReadOnlyList<Button>? buttons)
    {
        var declarations = new Dictionary<string, GroupSpec>(StringComparer.Ordinal);
        foreach (var attribute in GroupAttributes(fields, buttons))
        {
            if (Group(attribute) is { } group && IsDeclaration(group))
            {
                declarations.TryAdd(group.Name, group);
            }
        }
        return declarations;
    }

    static IEnumerable<Attribute> GroupAttributes(IReadOnlyList<FormField> fields, IReadOnlyList<Button>? buttons) =>
        fields.SelectMany(static field => field.Metadata?.Attributes ?? [])
            .Concat(buttons?.SelectMany(static button => button.GroupAttributes) ?? []);

    /// <summary>Tabs and unnamed groups declare no path; every other named group declares its path.</summary>
    static bool IsDeclaration(GroupSpec group) => group.Kind != FormGroupKind.Tab && group.Name.Length > 0;

    static IReadOnlyList<GroupSpec> Expand(GroupSpec group, IReadOnlyDictionary<string, GroupSpec> declarations)
    {
        if (group.Kind == FormGroupKind.Tab || !group.Name.Contains('/'))
        {
            return [group];
        }

        var parts = group.Name.Split('/');
        var result = new GroupSpec[parts.Length];
        for (var index = 0; index < parts.Length; index++)
        {
            var path = string.Join('/', parts.Take(index + 1));
            result[index] = declarations.GetValueOrDefault(path, group) with { Name = parts[index] };
        }
        return result;
    }

    internal static bool IsGroup(Attribute attribute) => Group(attribute) is not null;

    /// <summary>Finds the sibling group a member joins, or adds it. A group sorts by its order, or by the priority
    /// of its first member (<paramref name="anchor"/>) when it declares none.</summary>
    static Entry FindOrAddGroup(List<Entry> siblings, GroupSpec spec, int index, float anchor)
    {
        var entry = siblings.FirstOrDefault(candidate => candidate.Group is { } current
            && current.Kind == spec.Kind && current.Name == spec.Name);
        if (entry is not null)
        {
            return entry;
        }

        entry = new Entry(new GroupBuilder(spec, index)) { Key = float.IsNaN(spec.Order) ? anchor : spec.Order };
        siblings.Add(entry);
        return entry;
    }

    static IReadOnlyList<GroupSpec> Groups(FormField field)
    {
        var groups = new List<GroupSpec>();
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

    /// <summary>The group an attribute declares; an unnamed box or horizontal group has an empty name and shares
    /// one group with the other unnamed members of its container.</summary>
    static GroupSpec? Group(Attribute attribute) =>
        (GroupCore(attribute) ?? GroupAdditional(attribute)) is { } group
            ? group with { Order = attribute is PropertyGroupAttribute ordered ? ordered.Order : float.NaN }
            : null;

    static GroupSpec? GroupCore(Attribute attribute) => attribute switch
    {
        BoxGroupAttribute box => Box(box),
        FoldoutGroupAttribute foldout => new GroupSpec(FormGroupKind.Foldout, foldout.Name, foldout.Expanded,
            FormGroupStyle.Default),
        TabGroupAttribute tab => new GroupSpec(FormGroupKind.Tab, TabName(tab.Name), true, FormGroupStyle.Default),
        HorizontalGroupAttribute horizontal => Horizontal(horizontal),
        VerticalGroupAttribute vertical => Named(FormGroupKind.Vertical, vertical.Name),
        _ => null
    };

    static GroupSpec? GroupAdditional(Attribute attribute) => attribute switch
    {
        ColumnGroupAttribute column => Named(FormGroupKind.Column, column.Name),
        TitleGroupAttribute title => Named(FormGroupKind.Title, title.Name),
        ToggleGroupAttribute toggle => Named(FormGroupKind.Toggle, toggle.Name),
        ButtonGroupAttribute button => Named(FormGroupKind.Button, button.Name),
        _ => null
    };

    static GroupSpec Named(FormGroupKind kind, string name) => new(kind, name, true, FormGroupStyle.Default);

    static GroupSpec Box(BoxGroupAttribute group) =>
        new(FormGroupKind.Box, group.Name ?? string.Empty, true,
            FormGroupStyle.Default with
            {
                ShowLabel = group.ShowLabel,
                CenterLabel = group.CenterLabel,
                Title = group.LabelText
            });

    static GroupSpec Horizontal(HorizontalGroupAttribute group) =>
        new(FormGroupKind.Horizontal, group.Name ?? string.Empty, true,
            FormGroupStyle.Default with
            {
                Width = group.Width,
                MarginLeft = group.MarginLeft,
                MarginRight = group.MarginRight,
                Gap = group.Gap,
                Title = group.Title,
                LabelWidth = group.LabelWidth,
                PaddingLeft = group.PaddingLeft,
                PaddingRight = group.PaddingRight,
                MinWidth = group.MinWidth,
                MaxWidth = group.MaxWidth
            });

    static string TabName(string name)
    {
        var parts = name.Split('/', 2);
        return parts[0] + "/" + (parts.Length == 2 ? parts[1] : "Default");
    }

    /// <summary>Sorts siblings by key; the sort is stable, so equal keys keep their declaration order.</summary>
    static IReadOnlyList<FormLayoutItem> Freeze(List<Entry> entries) =>
        entries.OrderBy(static entry => entry.Key).Select(static entry =>
        entry.Group is { } group
            ? new FormLayoutItem(null, new FormGroup(group.Kind, group.Name, group.Expanded, group.FirstFieldIndex,
                Freeze(group.Items))
            { Style = group.Style })
            : entry.Field is { } field ? new FormLayoutItem(field, null)
            : new FormLayoutItem(null, null) { Button = entry.Button }).ToArray();

    sealed class Entry(FormField? field)
    {
        internal FormField? Field { get; } = field;
        internal Button? Button { get; private init; }
        internal GroupBuilder? Group { get; } = null;

        /// <summary>The sibling sort key: a field's priority, a group's order or its first member's priority.</summary>
        internal float Key { get; init; }

        internal Entry(GroupBuilder group) : this((FormField?)null) => Group = group;
        internal Entry(Button button) : this((FormField?)null) => Button = button;
    }

    sealed class GroupBuilder(GroupSpec spec, int firstFieldIndex)
    {
        internal FormGroupKind Kind { get; } = spec.Kind;
        internal string Name { get; } = spec.Name;
        internal bool Expanded { get; } = spec.Expanded;
        internal FormGroupStyle Style { get; } = spec.Style;
        internal int FirstFieldIndex { get; } = firstFieldIndex;
        internal List<Entry> Items { get; } = [];
    }
}
