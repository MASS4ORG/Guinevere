namespace Autoformers;

static partial class FormLayout
{
    /// <summary>The group an attribute declares; an unnamed box, horizontal or vertical group has an empty name and
    /// shares one group with the other unnamed members of its container.</summary>
    static GroupSpec? Group(Attribute attribute) =>
        attribute is PropertyGroupAttribute ordered && (GroupCore(attribute) ?? GroupAdditional(attribute)) is { } group
            ? WithCommon(group, ordered)
            : null;

    static GroupSpec WithCommon(GroupSpec group, PropertyGroupAttribute ordered) =>
        group with
        {
            Order = ordered.Order,
            Style = group.Style with
            {
                VisibleIf = ordered.VisibleIf,
                HideWhenEmpty = ordered.HideWhenChildrenAreInvisible
            }
        };

    static GroupSpec? GroupCore(Attribute attribute) => attribute switch
    {
        BoxGroupAttribute box => Box(box),
        FoldoutGroupAttribute foldout => new GroupSpec(FormGroupKind.Foldout, foldout.Name, foldout.Expanded,
            FormGroupStyle.Default with { ExpandedDefined = foldout.HasDefinedExpanded }),
        TabGroupAttribute tab => Tab(tab),
        HorizontalGroupAttribute horizontal => Horizontal(horizontal),
        VerticalGroupAttribute vertical => Vertical(vertical),
        _ => null
    };

    static GroupSpec? GroupAdditional(Attribute attribute) => attribute switch
    {
        ColumnGroupAttribute column => Named(FormGroupKind.Column, column.Name),
        TitleGroupAttribute title => Title(title),
        ToggleGroupAttribute toggle => Named(FormGroupKind.Toggle, toggle.Name,
            FormGroupStyle.Default with { CollapseOthers = toggle.CollapseOthersOnExpand }),
        ButtonGroupAttribute button => Named(FormGroupKind.Button, button.Name,
            FormGroupStyle.Default with
            {
                ButtonHeight = button.ButtonHeight,
                ButtonAlignment = button.ButtonAlignment,
                Stretch = button.Stretch,
                IconAlignment = button.IconAlignment
            }),
        _ => null
    };

    static GroupSpec Named(FormGroupKind kind, string name, FormGroupStyle? style = null) =>
        new(kind, name, true, style ?? FormGroupStyle.Default);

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
            FormGroupStyle.Default with { Gap = group.Gap, Title = group.Title, LabelWidth = group.LabelWidth });

    static GroupSpec Vertical(VerticalGroupAttribute group) =>
        new(FormGroupKind.Vertical, group.Name ?? string.Empty, true,
            FormGroupStyle.Default with { PaddingTop = group.PaddingTop, PaddingBottom = group.PaddingBottom });

    static GroupSpec Title(TitleGroupAttribute group) =>
        new(FormGroupKind.Title, group.Name, true,
            FormGroupStyle.Default with
            {
                Subtitle = group.Subtitle,
                Alignment = group.Alignment,
                HorizontalLine = group.HorizontalLine,
                BoldTitle = group.BoldTitle,
                Indent = group.Indent
            });

    /// <summary>Merges a later declaration of a group into the earlier one: each setting the earlier declaration
    /// leaves at its default takes the later value. Declarations of another kind are ignored.</summary>
    static GroupSpec Combine(GroupSpec first, GroupSpec next)
    {
        if (first.Kind != next.Kind)
        {
            return first;
        }

        var (a, b, none) = (first.Style, next.Style, FormGroupStyle.Default);
        T Pick<T>(Func<FormGroupStyle, T> read) => IsUnset(read(a), read(none)) ? read(b) : read(a);
        return first with
        {
            Expanded = first.Style.ExpandedDefined || !next.Style.ExpandedDefined ? first.Expanded : next.Expanded,
            Order = float.IsNaN(first.Order) ? next.Order : first.Order,
            Style = a with
            {
                ShowLabel = Pick(static style => style.ShowLabel),
                CenterLabel = Pick(static style => style.CenterLabel),
                Gap = Pick(static style => style.Gap),
                Title = Pick(static style => style.Title),
                LabelWidth = Pick(static style => style.LabelWidth),
                VisibleIf = Pick(static style => style.VisibleIf),
                HideWhenEmpty = Pick(static style => style.HideWhenEmpty),
                PaddingTop = Pick(static style => style.PaddingTop),
                PaddingBottom = Pick(static style => style.PaddingBottom),
                Subtitle = Pick(static style => style.Subtitle),
                Alignment = Pick(static style => style.Alignment),
                HorizontalLine = Pick(static style => style.HorizontalLine),
                BoldTitle = Pick(static style => style.BoldTitle),
                Indent = Pick(static style => style.Indent),
                TabIcon = Pick(static style => style.TabIcon),
                TabColor = Pick(static style => style.TabColor),
                TabLayout = Pick(static style => style.TabLayout),
                FixedHeight = Pick(static style => style.FixedHeight),
                Paddingless = Pick(static style => style.Paddingless),
                HideSingleTab = Pick(static style => style.HideSingleTab),
                ButtonHeight = Pick(static style => style.ButtonHeight),
                ButtonAlignment = Pick(static style => style.ButtonAlignment),
                Stretch = Pick(static style => style.Stretch),
                IconAlignment = Pick(static style => style.IconAlignment),
                ExpandedDefined = first.Style.ExpandedDefined || next.Style.ExpandedDefined,
                CollapseOthers = Pick(static style => style.CollapseOthers)
            }
        };
    }

    static bool IsUnset<T>(T value, T unset) =>
        value is float number && unset is float zero
            ? MathF.Abs(number - zero) < 1e-6f
            : EqualityComparer<T>.Default.Equals(value, unset);
}
