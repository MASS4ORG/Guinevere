namespace Autoformers;

static partial class FormLayout
{
    /// <summary>A group as one attribute or declaration describes it; NaN <paramref name="Order"/> anchors it at
    /// its first member. <paramref name="Path"/> is the full slash-separated path of the group; a tab declaration
    /// names its set in <paramref name="Name"/> and its tab in <paramref name="Page"/>.</summary>
    internal readonly record struct GroupSpec(FormGroupKind Kind, string Name, bool Expanded, FormGroupStyle Style,
        float Order = float.NaN, string Path = "", string Page = "");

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
        var priority = field.Metadata?.Priority ?? 0;
        var attributes = field.Metadata?.Attributes ?? [];
        foreach (var chain in Chains(Groups(field)))
        {
            var siblings = roots;
            GroupSpec? parent = null;
            foreach (var group in ExpandAll(chain, declarations))
            {
                var entry = FindOrAddGroup(siblings, group, index, priority, CellIn(parent, attributes));
                siblings = entry.Group!.Items;
                parent = group;
            }

            siblings.Add(new Entry(field) { Key = priority, Cell = CellIn(parent, attributes) });
        }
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
        foreach (var groups in ButtonGroups(button, declarations))
        {
            var siblings = roots;
            GroupSpec? parent = null;
            foreach (var group in groups)
            {
                siblings = FindOrAddGroup(siblings, group, index, button.Priority,
                        CellIn(parent, button.GroupAttributes))
                    .Group!.Items;
                parent = group;
            }
            siblings.Add(new Entry(button)
            {
                Key = button.Priority,
                Cell = CellIn(parent, button.GroupAttributes)
            });
        }
    }

    /// <summary>The group chains a button sits in: one per tab it is on, from its group attributes, or else one
    /// button group named by its name.</summary>
    static IEnumerable<IReadOnlyList<GroupSpec>> ButtonGroups(Button button,
        IReadOnlyDictionary<string, GroupSpec> declarations)
    {
        var specs = button.GroupAttributes.Select(Group).Where(static group => group is not null)
            .Select(static group => group!.Value).ToArray();
        if (specs.Length > 0)
        {
            return Chains(specs).Select(IReadOnlyList<GroupSpec> (chain) => [.. ExpandAll(chain, declarations)]);
        }

        return [button.GroupName is null
            ? []
            : Expand(new GroupSpec(FormGroupKind.Button, button.GroupName, true, FormGroupStyle.Default),
                declarations)];
    }

    /// <summary>Expands a chain of declarations into nested groups; a declaration that repeats the groups of the one
    /// before it continues inside them instead of opening them again.</summary>
    static IEnumerable<GroupSpec> ExpandAll(IEnumerable<GroupSpec> groups,
        IReadOnlyDictionary<string, GroupSpec> declarations)
    {
        IReadOnlyList<GroupSpec> previous = [];
        foreach (var group in groups)
        {
            var parts = Expand(group, declarations);
            var skip = 0;
            while (skip < previous.Count && skip < parts.Count - 1 && previous[skip].Kind == parts[skip].Kind
                && previous[skip].Path == parts[skip].Path)
            {
                skip++;
            }

            foreach (var part in parts.Skip(skip))
            {
                yield return part;
            }
            previous = parts;
        }
    }

    /// <summary>Every declaration of a path merged into one, in declaration order: a setting changed from its
    /// default by any member's attribute applies to the whole group.</summary>
    static Dictionary<string, GroupSpec> Declarations(IReadOnlyList<FormField> fields, IReadOnlyList<Button>? buttons)
    {
        var declarations = new Dictionary<string, GroupSpec>(StringComparer.Ordinal);
        foreach (var attribute in GroupAttributes(fields, buttons))
        {
            if (Group(attribute) is not { } group)
            {
                continue;
            }

            if (group.Kind == FormGroupKind.Tab)
            {
                Declare(declarations, SetKey(group.Name), group);
                Declare(declarations, PageKey(group.Name, group.Page),
                    group with { Kind = FormGroupKind.TabPage, Name = group.Page, Order = float.NaN });
            }
            else
            {
                Declare(declarations, Key(group), group);
            }
        }
        return declarations;
    }

    static void Declare(Dictionary<string, GroupSpec> declarations, string key, GroupSpec group) =>
        declarations[key] = declarations.TryGetValue(key, out var first) ? Combine(first, group) : group;

    static IEnumerable<Attribute> GroupAttributes(IReadOnlyList<FormField> fields, IReadOnlyList<Button>? buttons) =>
        fields.SelectMany(static field => field.Metadata?.Attributes ?? [])
            .Concat(buttons?.SelectMany(static button => button.GroupAttributes) ?? []);

    /// <summary>The declaration key: a named group's path, or the kind for an unnamed group.</summary>
    static string Key(GroupSpec group) => group.Name.Length > 0 ? group.Name : "\0" + group.Kind;

    /// <summary>The cell this member's own horizontal attribute sets in its <paramref name="parent"/> group; the
    /// default when the parent is not horizontal or the member declares none for it.</summary>
    static FormCellStyle CellIn(GroupSpec? parent, IEnumerable<Attribute> attributes) =>
        parent is { Kind: FormGroupKind.Horizontal } row
        && attributes.OfType<HorizontalGroupAttribute>().FirstOrDefault(horizontal =>
            string.Equals(horizontal.Name ?? string.Empty, row.Path, StringComparison.Ordinal)) is { } own
            ? new FormCellStyle(own.Width, own.MarginLeft, own.MarginRight, own.PaddingLeft, own.PaddingRight,
                own.MinWidth, own.MaxWidth)
            : FormCellStyle.Default;

    internal static bool IsGroup(Attribute attribute) => Group(attribute) is not null;

    /// <summary>Finds the sibling group a member joins, or adds it. A group sorts by its order, or by the priority
    /// of its first member (<paramref name="anchor"/>) when it declares none.</summary>
    static Entry FindOrAddGroup(List<Entry> siblings, GroupSpec spec, int index, float anchor, FormCellStyle cell)
    {
        var entry = siblings.FirstOrDefault(candidate => candidate.Group is { } current
            && current.Kind == spec.Kind && current.Name == spec.Name);
        if (entry is not null)
        {
            return entry;
        }

        entry = new Entry(new GroupBuilder(spec, index))
        {
            Key = float.IsNaN(spec.Order) ? anchor : spec.Order,
            Cell = cell
        };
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

    /// <summary>Sorts siblings by key; the sort is stable, so equal keys keep their declaration order.</summary>
    static IReadOnlyList<FormLayoutItem> Freeze(List<Entry> entries) =>
        entries.OrderBy(static entry => entry.Key).Select(static entry =>
        entry.Group is { } group
            ? new FormLayoutItem(null, new FormGroup(group.Kind, group.Name, group.Expanded, group.FirstFieldIndex,
                Freeze(group.Items))
            { Style = group.Style })
            { Cell = entry.Cell }
            : entry.Field is { } field ? new FormLayoutItem(field, null) { Cell = entry.Cell }
            : new FormLayoutItem(null, null) { Button = entry.Button, Cell = entry.Cell }).ToArray();

    sealed class Entry(FormField? field)
    {
        internal FormField? Field { get; } = field;
        internal Button? Button { get; private init; }
        internal GroupBuilder? Group { get; } = null;

        /// <summary>The sibling sort key: a field's priority, a group's order or its first member's priority.</summary>
        internal float Key { get; init; }

        /// <summary>The cell this entry's own attribute sets when its parent is a horizontal group.</summary>
        internal FormCellStyle Cell { get; init; } = FormCellStyle.Default;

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
