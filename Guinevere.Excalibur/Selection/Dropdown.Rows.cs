namespace Guinevere;

public static partial class ControlsExtensions
{
    /// <summary>One visible popup row: a leaf option or an expandable group.</summary>
    /// <param name="Option">The option index of a leaf, or -1 for a group.</param>
    /// <param name="Text">The row's text.</param>
    /// <param name="Depth">The nesting level.</param>
    /// <param name="Path">The group's path, or empty for a leaf.</param>
    /// <param name="Expanded">Whether a group shows its children.</param>
    internal readonly record struct DropdownRow(int Option, string Text, int Depth, string Path, bool Expanded);

    sealed class RowNode(string name, string path, int option)
    {
        internal string Name { get; } = name;
        internal string Path { get; } = path;
        internal int Option { get; } = option;
        internal List<RowNode> Children { get; } = [];
    }

    /// <summary>
    /// The rows a popup shows. A query gives a flat list of matching full labels; otherwise a tree separator groups
    /// labels by path; otherwise every option is a leaf.
    /// </summary>
    internal static List<DropdownRow> BuildDropdownRows(IReadOnlyList<Content> options, char? separator, bool expandAll,
        ISet<string> toggled, string query)
    {
        var rows = new List<DropdownRow>();
        var searching = !string.IsNullOrWhiteSpace(query);
        if (separator is not { } split || searching)
        {
            for (var i = 0; i < options.Count; i++)
            {
                if (!searching || (options[i].Label ?? "").Contains(query.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    rows.Add(new DropdownRow(i, options[i].Label ?? "", 0, "", false));
                }
            }

            return rows;
        }

        var root = new RowNode("", "", -1);
        for (var i = 0; i < options.Count; i++)
        {
            var node = root;
            var parts = (options[i].Label ?? "").Split(split, StringSplitOptions.RemoveEmptyEntries);
            for (var p = 0; p < parts.Length - 1; p++)
            {
                var path = string.Join(split, parts.Take(p + 1));
                var group = node.Children.Find(child => child.Option < 0 && child.Path == path);
                if (group is null)
                {
                    group = new RowNode(parts[p], path, -1);
                    node.Children.Add(group);
                }

                node = group;
            }

            node.Children.Add(new RowNode(parts.Length > 0 ? parts[^1] : "", "", i));
        }

        Flatten(root, 0, expandAll, toggled, rows);
        return rows;
    }

    static void Flatten(RowNode node, int depth, bool expandAll, ISet<string> toggled, List<DropdownRow> rows)
    {
        foreach (var child in node.Children)
        {
            if (child.Option >= 0)
            {
                rows.Add(new DropdownRow(child.Option, child.Name, depth, "", false));
                continue;
            }

            var expanded = expandAll != toggled.Contains(child.Path);
            rows.Add(new DropdownRow(-1, child.Name, depth, child.Path, expanded));
            if (expanded)
            {
                Flatten(child, depth + 1, expandAll, toggled, rows);
            }
        }
    }
}
