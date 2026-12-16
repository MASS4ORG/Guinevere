namespace Autoformers;

static partial class FormGroups
{
    /// <summary>One tab of a tab group as the strip shows it: its name, glyph and resolved name color.</summary>
    internal readonly record struct TabPageView(string Name, string? Icon, Color? Color);

    /// <summary>
    /// Draws a tab group: a strip of tab buttons and the selected page below it. Without
    /// <see cref="FormGroupStyle.Paddingless"/> the frame pads the page; a fixed-height group reserves the tallest page
    /// drawn so far; a single-page group with <see cref="FormGroupStyle.HideSingleTab"/> draws only the page. The
    /// multi-row layout starts a new strip row where the tabs no longer fit the width the group had last frame.
    /// </summary>
    internal static void DrawTabGroup(Gui gui, string id, FormGroupStyle set, IReadOnlyList<TabPageView> pages,
        FormRenderContext context, Action<int> drawPage)
    {
        var names = pages.Select(static page => page.Name).ToArray();
        var selected = context.SelectedTab(id, names, gui.Pass);
        var index = Array.IndexOf(names, selected);
        var style = new FormStyle(gui);
        if (set.HideSingleTab && pages.Count == 1)
        {
            using (gui.Node(-1, -1, $"{id}/body").ExpandWidth().Direction(Axis.Vertical).Gap(2f).Enter())
            {
                drawPage(0);
            }
            return;
        }

        var depth = style.Depth;
        var inset = set.Paddingless ? 0f : style.CompartmentPadding;
        using (gui.Node(-1, -1, $"{id}/group").Direction(Axis.Vertical).Gap(2f).Width(Size.Expand())
                   .Padding(inset, inset, inset, inset).Enter())
        {
            DrawCompartment(gui, style, depth);
            var active = (string?)selected;
            foreach (var (row, rowIndex) in TabRows(gui, id, set, pages, style, context)
                         .Select(static (row, number) => (row, number)))
            {
                gui.TabStrip(ref active, tabs => AddTabs(gui, tabs, row), id: $"{id}/head{rowIndex}");
            }

            if (gui.Pass == Pass.Pass2Render && active is not null && active != selected)
            {
                context.SelectedTabs[id] = active;
            }

            DrawTabBody(gui, id, set, depth, context, () => drawPage(index));
        }
    }

    static void DrawTabBody(Gui gui, string id, FormGroupStyle set, int depth, FormRenderContext context,
        Action drawPage)
    {
        var reserved = set.FixedHeight ? context.Presented($"{id}/fixed", gui.Pass, () => context.TabHeight(id)) : 0f;
        var body = gui.Node(-1, -1, $"{id}/body").ExpandWidth().Direction(Axis.Vertical).Gap(2f);
        if (reserved > 0f)
        {
            body = body.MinHeight(Size.Pixels(reserved));
        }

        using (body.Enter())
        {
            gui.CurrentNodeScope.Set(ControlStyles.Value<FormNestingDepth, int>(depth + 1));
            drawPage();
            if (set.FixedHeight && gui.Pass == Pass.Pass2Render)
            {
                context.RecordTabHeight(id, gui.CurrentNode.Rect.H);
            }
        }
    }

    static void AddTabs(Gui gui, TabBuilder tabs, IReadOnlyList<TabPageView> row)
    {
        foreach (var page in row)
        {
            var text = string.IsNullOrEmpty(page.Icon) ? page.Name : $"{page.Icon} {page.Name}";
            if (page.Color is { } color)
            {
                var size = gui.ControlStyle.CompactFontSize;
                tabs.Tab(Content.Build(() => gui.DrawText(text, size, color)).Labeled(text), key: page.Name);
            }
            else
            {
                tabs.Tab(text, key: page.Name);
            }
        }
    }

    /// <summary>The strip rows: one for the shrink layout, else as many as the tabs need for the width the group had
    /// on the previous frame, read once per frame so both passes agree.</summary>
    static IReadOnlyList<IReadOnlyList<TabPageView>> TabRows(Gui gui, string id, FormGroupStyle set,
        IReadOnlyList<TabPageView> pages, FormStyle style, FormRenderContext context)
    {
        if (gui.Pass == Pass.Pass2Render)
        {
            context.RecordTabWidth(id, gui.CurrentNode.Rect.W);
        }

        var available = set.TabLayout == TabLayouting.Shrink ? 0f : context.Presented($"{id}/width", gui.Pass,
            () => context.TabWidth(id));
        var rows = new List<IReadOnlyList<TabPageView>>();
        var row = new List<TabPageView>();
        var used = 0f;
        foreach (var page in pages)
        {
            var width = (page.Name.Length + (string.IsNullOrEmpty(page.Icon) ? 0 : 2)) * style.FontSize * 0.6f + 24f;
            if (row.Count > 0 && available > 0f && used + width > available)
            {
                rows.Add(row);
                (row, used) = ([], 0f);
            }

            row.Add(page);
            used += width;
        }

        rows.Add(row);
        return rows;
    }
}
