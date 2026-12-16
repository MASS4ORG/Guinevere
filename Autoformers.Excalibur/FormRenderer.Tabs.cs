namespace Autoformers;

public static partial class FormRenderer
{
    /// <summary>Draws a tab group's strip and its selected page; a page whose members are all hidden has no tab.
    /// </summary>
    static void DrawTabSet(Gui gui, FormGroup set, string groupId, FormRenderContext context)
    {
        var pages = VisiblePages(gui, set, groupId, context);
        if (pages.Count == 0)
        {
            return;
        }

        var owner = RuleOwner(set.Items)!;
        var views = pages.Select((page, index) => new FormGroups.TabPageView(page.Name, page.Style.TabIcon,
            FormIcons.ResolveColor(gui, owner, page.Style.TabColor, $"{groupId}/tab{index}", context))).ToArray();
        FormGroups.DrawTabGroup(gui, groupId, set.Style, views, context, index =>
        {
            var page = pages[index];
            var members = Flatten(page.Items);
            DrawLayout(gui, page.Items, members, GroupId(groupId, page), context);
        });
    }

    /// <summary>The pages of a tab group that draw something this frame.</summary>
    static IReadOnlyList<FormGroup> VisiblePages(Gui gui, FormGroup set, string groupId, FormRenderContext context) =>
        [.. set.Items.Select(static item => item.Group).OfType<FormGroup>()
            .Where(page => GroupShown(gui, page, GroupId(groupId, page), context))];
}
