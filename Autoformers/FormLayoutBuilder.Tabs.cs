namespace Autoformers;

static partial class FormLayout
{
    static string SetKey(string path) => "\u0001set:" + path;

    static string PageKey(string setPath, string page) => $"\u0001page:{setPath}/{page}";

    static GroupSpec Tab(TabGroupAttribute tab) =>
        new(FormGroupKind.Tab, tab.Group, true,
            FormGroupStyle.Default with
            {
                TabIcon = tab.Icon,
                TabColor = tab.TextColor,
                TabLayout = tab.TabLayouting,
                FixedHeight = tab.UseFixedHeight,
                Paddingless = tab.Paddingless,
                HideSingleTab = tab.HideTabGroupIfTabGroupOnlyHasOneTab
            }, Page: tab.TabName);

    /// <summary>Splits a member's declarations into the chains it is placed in. Each tab declaration that does not
    /// lie inside the tab before it starts another chain, which puts the member on that tab as well.</summary>
    static IEnumerable<IReadOnlyList<GroupSpec>> Chains(IEnumerable<GroupSpec> specs)
    {
        var chain = new List<GroupSpec>();
        foreach (var spec in specs)
        {
            if (chain.Count > 0 && chain[^1] is { Kind: FormGroupKind.Tab } previous && spec.Kind == FormGroupKind.Tab
                && !spec.Name.StartsWith($"{previous.Name}/{previous.Page}/", StringComparison.Ordinal))
            {
                yield return chain;
                chain = [];
            }
            chain.Add(spec);
        }

        yield return chain;
    }

    /// <summary>The groups one declaration opens, outermost first. A tab declaration opens its parent groups, then
    /// its tab set and the tab page; a path through an earlier declared tab set takes the next segment as that set's
    /// page.</summary>
    static IReadOnlyList<GroupSpec> Expand(GroupSpec group, IReadOnlyDictionary<string, GroupSpec> declarations)
    {
        var parts = group.Name.Split('/');
        var isTab = group.Kind == FormGroupKind.Tab;
        var limit = isTab ? parts.Length - 1 : parts.Length;
        var result = new List<GroupSpec>();
        for (var index = 0; index < limit; index++)
        {
            var path = string.Join('/', parts.Take(index + 1));
            if (index + 1 < limit && declarations.ContainsKey(SetKey(path)))
            {
                result.AddRange(TabParts(path, parts[index], parts[index + 1], group, declarations));
                index++;
                continue;
            }

            var key = index == 0 && parts.Length == 1 ? Key(group) : path;
            var fallback = isTab ? new GroupSpec(FormGroupKind.Vertical, string.Empty, true, FormGroupStyle.Default)
                : group;
            var declared = declarations.TryGetValue(key, out var found)
                && (index < parts.Length - 1 || found.Kind == group.Kind)
                ? found
                : fallback;
            result.Add(declared with { Name = parts[index], Path = path });
        }

        if (isTab)
        {
            result.AddRange(TabParts(group.Name, parts[^1], group.Page, group, declarations));
        }

        return result;
    }

    static IEnumerable<GroupSpec> TabParts(string setPath, string setName, string page, GroupSpec fallback,
        IReadOnlyDictionary<string, GroupSpec> declarations)
    {
        var set = declarations.TryGetValue(SetKey(setPath), out var declaredSet) ? declaredSet : fallback;
        var tab = declarations.TryGetValue(PageKey(setPath, page), out var declaredPage)
            ? declaredPage
            : fallback with { Kind = FormGroupKind.TabPage, Order = float.NaN };
        yield return set with { Name = setName, Path = setPath, Page = string.Empty };
        yield return tab with { Name = page, Path = $"{setPath}/{page}", Page = string.Empty };
    }
}
