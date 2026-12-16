namespace Autoformers;

/// <summary>Lets a form assign one of a field's filtered runtime types before expanding its value.</summary>
static class TypeFilterDrawer
{
    const int GroupFromCount = 10;
    static readonly Dictionary<Type, string> Keywords = new()
    {
        [typeof(int)] = "int",
        [typeof(uint)] = "uint",
        [typeof(long)] = "long",
        [typeof(ulong)] = "ulong",
        [typeof(short)] = "short",
        [typeof(ushort)] = "ushort",
        [typeof(byte)] = "byte",
        [typeof(sbyte)] = "sbyte",
        [typeof(float)] = "float",
        [typeof(double)] = "double",
        [typeof(decimal)] = "decimal",
        [typeof(bool)] = "bool",
        [typeof(char)] = "char",
        [typeof(string)] = "string",
        [typeof(object)] = "object"
    };

    const string NoneLabel = "(None)";

    /// <summary>Draws the picker as its own labelled row.</summary>
    internal static void Draw(Gui gui, FormField field, string id, FormRenderContext context)
    {
        FormControls.Row(gui, field.Label, $"{id}/type", () => DrawPicker(gui, field, id, context),
            context.Modified(field));
    }

    /// <summary>Draws the type dropdown alone, for a row or a heading to host.</summary>
    internal static void DrawPicker(Gui gui, FormField field, string id, FormRenderContext context)
    {
        var types = field.SelectableTypes(context.CanInline);
        var withNone = field.AllowsNullType;
        var grouped = types.Count >= GroupFromCount;
        var contents = new List<Content>(types.Count + 1);
        if (withNone)
        {
            contents.Add(NoneLabel);
        }

        contents.AddRange(types.Select(type => (Content)Label(type, grouped)));
        var offset = withNone ? 1 : 0;
        var current = field.GetValue();
        var selectedIndex = field.HasMixedValue ? -1
            : current is null ? withNone ? 0 : -1
            : IndexOf(types, current.GetType()) is var found and >= 0 ? found + offset : -1;
        var initialIndex = selectedIndex;
        var style = new FormStyle(gui);
        var filter = field.TypeFilter;
        var title = context.Presented($"{id}/type/title", gui.Pass, () => field.DropdownTitle(filter?.DropdownTitle));
        var popup = new DropdownPopup
        {
            Title = title,
            SearchThreshold = GroupFromCount,
            TreeSeparator = grouped ? '/' : null
        };

        gui.CurrentNodeScope.Set(ControlStyles.Value<ControlFontSize, float>(style.FontSize));
        gui.Dropdown(contents, ref selectedIndex, field.HasMixedValue ? "—" : title ?? "Select a type...",
                enabled: !field.IsReadOnly && contents.Count > 0, id: $"{id}/type/value", popup: popup)
            .Width(Size.Expand()).Height(style.RowHeight);

        if (gui.Pass == Pass.Pass1Build && selectedIndex != initialIndex && selectedIndex >= 0)
        {
            if (selectedIndex < offset)
            {
                field.SelectType(null);
            }
            else if (selectedIndex - offset < types.Count)
            {
                field.SelectType(types[selectedIndex - offset]);
            }
        }
    }

    /// <summary>A type's picker label: generic arguments as <c>List&lt;int&gt;</c>, nesting as <c>Outer.Inner</c>.</summary>
    internal static string FriendlyName(Type type)
    {
        if (type.IsArray)
        {
            return $"{FriendlyName(type.GetElementType()!)}[]";
        }

        if (Keywords.TryGetValue(type, out var keyword))
        {
            return keyword;
        }

        var name = type.Name;
        var arguments = type.IsGenericType ? type.GetGenericArguments() : [];
        var inherited = type.DeclaringType?.GetGenericArguments().Length ?? 0;
        if (type.IsGenericType && name.IndexOf('`') is var tick and >= 0)
        {
            name = name[..tick];
            var own = arguments.Skip(inherited).ToArray();
            if (own.Length > 0)
            {
                name = $"{name}<{string.Join(", ", own.Select(FriendlyName))}>";
            }
        }

        return type.DeclaringType is { } outer ? $"{FriendlyName(outer)}.{name}" : name;
    }

    static string Label(Type type, bool grouped) => grouped && !string.IsNullOrEmpty(type.Namespace)
        ? $"{type.Namespace.Replace('.', '/')}/{FriendlyName(type)}"
        : FriendlyName(type);

    /// <summary>The entry for the current type; a null current type matches none and gives -1.</summary>
    static int IndexOf(IReadOnlyList<Type> types, Type? current)
    {
        for (var i = 0; i < types.Count; i++)
        {
            if (types[i] == current)
            {
                return i;
            }
        }

        return -1;
    }
}
