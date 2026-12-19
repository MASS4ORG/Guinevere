namespace Guinevere;

/// <summary>
/// The styles of semantic token types for one frame. A type is colored by the <c>semantic-&lt;type&gt;</c> rule of the
/// sheets, or <c>semantic-&lt;type&gt;-&lt;modifier&gt;</c> for its first modifier with a rule; a type no sheet styles
/// takes the color of the closest <see cref="SyntaxKind"/>, and an unknown type is not colored at all.
/// </summary>
sealed class SemanticStyles
{
    static readonly Dictionary<string, SyntaxKind> Fallback = new(StringComparer.OrdinalIgnoreCase)
    {
        ["keyword"] = SyntaxKind.Keyword,
        ["modifier"] = SyntaxKind.Keyword,
        ["type"] = SyntaxKind.Type,
        ["class"] = SyntaxKind.Type,
        ["struct"] = SyntaxKind.Type,
        ["interface"] = SyntaxKind.Type,
        ["enum"] = SyntaxKind.Type,
        ["record"] = SyntaxKind.Type,
        ["delegate"] = SyntaxKind.Type,
        ["typeParameter"] = SyntaxKind.Type,
        ["namespace"] = SyntaxKind.Type,
        ["function"] = SyntaxKind.Function,
        ["method"] = SyntaxKind.Function,
        ["event"] = SyntaxKind.Function,
        ["string"] = SyntaxKind.String,
        ["regexp"] = SyntaxKind.String,
        ["number"] = SyntaxKind.Number,
        ["comment"] = SyntaxKind.Comment,
        ["operator"] = SyntaxKind.Operator,
        ["macro"] = SyntaxKind.Preprocessor,
        ["decorator"] = SyntaxKind.Preprocessor,
        ["enumMember"] = SyntaxKind.Constant,
        ["variable"] = SyntaxKind.Plain,
        ["parameter"] = SyntaxKind.Plain,
        ["property"] = SyntaxKind.Plain,
        ["field"] = SyntaxKind.Plain,
    };

    readonly Dictionary<(string Type, IReadOnlyList<string>? Modifiers), TextSpanStyle?> _cache = [];

    /// <summary>Forgets the resolved styles, so the next lookups read the sheets again.</summary>
    internal void Clear() => _cache.Clear();

    /// <summary>The style of a token, or null to leave the highlighter's color.</summary>
    internal TextSpanStyle? StyleOf(Gui gui, in TextEditorColors colors, string type, IReadOnlyList<string>? modifiers)
    {
        if (!_cache.TryGetValue((type, modifiers), out var style))
        {
            style = Resolve(gui, colors, type, modifiers);
            _cache[(type, modifiers)] = style;
        }

        return style;
    }

    static TextSpanStyle? Resolve(Gui gui, in TextEditorColors colors, string type, IReadOnlyList<string>? modifiers)
    {
        foreach (var modifier in modifiers ?? [])
        {
            if (FromRule(gui, $"semantic-{type}-{modifier}") is { } modified)
            {
                return modified;
            }
        }

        if (FromRule(gui, $"semantic-{type}") is { } styled)
        {
            return styled;
        }

        if (!Fallback.TryGetValue(type, out var kind))
        {
            return null;
        }

        return kind == SyntaxKind.Plain ? TextSpanStyle.Colored(colors.Text) : colors.StyleOf(kind);
    }

    static TextSpanStyle? FromRule(Gui gui, string part)
    {
        var rule = gui.ResolvePart(part);
        if (rule.GetColor("color") is not { } color)
        {
            return null;
        }

        return new TextSpanStyle
        {
            Color = color,
            Italic = rule.Get("font-style")?.Trim().ToLowerInvariant() is "italic" or "oblique" ? true : null,
            Weight = rule.Get("font-weight")?.Trim().ToLowerInvariant() is "bold" or "700" ? 700 : null,
        };
    }
}
