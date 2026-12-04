namespace Guinevere;

/// <summary>A selector supporting compounds, descendant and direct-child combinators.</summary>
public sealed class Selector
{
    enum Combinator { None, Descendant, Child }
    sealed record Part(string? Type, string? Id, string[] Classes, StyleState State,
        string[] Modifiers, Combinator Relation, StyleTransition? Transition);
    readonly Part[] _parts;

    /// <summary>The built-in state required by the right-most compound selector.</summary>
    public StyleState Modifier => _parts[^1].State;

    /// <summary>The right-most compound's transition annotation, such as <c>:hover(0.15 ease-out)</c>, if any.</summary>
    public StyleTransition? Transition => _parts[^1].Transition;
    /// <summary>CSS-like cascade weight: ids = 100, classes/modifiers = 10, types = 1.</summary>
    public int Specificity { get; }

    internal bool HasCombinator => _parts.Length > 1;

    /// <summary>Whether any compound of the selector names an element id.</summary>
    internal bool UsesId => Array.Exists(_parts, static part => part.Id is not null);

    Selector(Part[] parts)
    {
        _parts = parts;
        Specificity = parts.Sum(static p => (p.Id is null ? 0 : 100)
                                     + (p.Classes.Length + p.Modifiers.Length + PopCount(p.State)) * 10
                                     + (p.Type is null or "*" ? 0 : 1));
    }

    /// <summary>
    /// Parses a selector such as <c>Panel &gt; Button.primary:checked:hover</c>; CSS escapes such as
    /// <c>icon#scene\.move</c> put a literal <c>.</c>, <c>#</c> or <c>:</c> in a name.
    /// </summary>
    public static Selector Parse(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var tokens = Tokenize(text);
        var parts = new List<Part>();
        var relation = Combinator.None;
        foreach (var token in tokens)
        {
            if (token == ">")
            {
                if (IsMisplacedChild(parts.Count, relation))
                {
                    throw new FormatException($"Malformed child combinator in '{text}'");
                }

                relation = Combinator.Child;
                continue;
            }

            relation = Relate(parts.Count, relation);
            parts.Add(ParsePart(token, relation, text));
            relation = Combinator.None;
        }
        if (!IsComplete(parts.Count, relation))
        {
            throw new FormatException($"Malformed selector '{text}'");
        }

        return new Selector([.. parts]);
    }

    /// <summary>Whether this selector matches the target and its nearest-first ancestor list.</summary>
    public bool Matches(in StyleTarget target)
    {
        if (!MatchesPart(_parts[^1], target))
        {
            return false;
        }

        var ancestors = target.Ancestors ?? [];
        var ancestorIndex = 0;
        for (var partIndex = _parts.Length - 2; partIndex >= 0; partIndex--)
        {
            ancestorIndex = MatchAncestor(_parts[partIndex], _parts[partIndex + 1].Relation, ancestors, ancestorIndex);
            if (ancestorIndex < 0)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Finds the ancestor a part matches from a position; returns the position after it, or -1 when none does.</summary>
    static int MatchAncestor(Part part, Combinator relation, IReadOnlyList<StyleTarget> ancestors, int ancestorIndex)
    {
        if (relation == Combinator.Child)
        {
            return ancestorIndex < ancestors.Count && MatchesPart(part, ancestors[ancestorIndex]) ? ancestorIndex + 1 : -1;
        }

        while (ancestorIndex < ancestors.Count && !MatchesPart(part, ancestors[ancestorIndex]))
        {
            ancestorIndex++;
        }
        return ancestorIndex < ancestors.Count ? ancestorIndex + 1 : -1;
    }

    static Part ParsePart(string text, Combinator relation, string whole)
    {
        text = StripAnnotations(text, whole, out var transition);
        var part = new PartBuilder(whole);
        var i = 0;
        while (i < text.Length)
        {
            var prefix = text[i];
            if (prefix is '.' or '#' or ':')
            {
                i++;
            }

            part.Add(prefix, ReadName(text, ref i, whole));
        }
        return part.Build(relation, transition);
    }

    /// <summary>Removes every <c>(…)</c> transition annotation, keeping the last one as the compound's transition.</summary>
    static string StripAnnotations(string text, string whole, out StyleTransition? transition)
    {
        transition = null;
        var open = text.IndexOf('(');
        if (open < 0)
        {
            return text;
        }

        var names = new System.Text.StringBuilder(text.Length);
        var start = 0;
        while (open >= 0)
        {
            var close = MatchingParenthesis(text, open);
            names.Append(text, start, open - start);
            try { transition = StyleTransition.Parse(text[(open + 1)..close]); }
            catch (FormatException error) { throw new FormatException($"{error.Message} in '{whole}'", error); }
            start = close + 1;
            open = text.IndexOf('(', start);
        }
        return names.Append(text, start, text.Length - start).ToString();
    }

    static int MatchingParenthesis(string text, int open)
    {
        var depth = 0;
        for (var i = open; i < text.Length; i++)
        {
            if (text[i] == '(')
            {
                depth++;
            }
            else if (text[i] == ')' && --depth == 0)
            {
                return i;
            }
        }
        return text.Length - 1;
    }

    /// <summary>Collects one compound selector's names by their prefix.</summary>
    sealed class PartBuilder(string whole)
    {
        readonly List<string> _classes = [];
        readonly List<string> _modifiers = [];
        string? _type;
        string? _id;
        StyleState _state;

        public void Add(char prefix, string value)
        {
            switch (prefix)
            {
                case '.': _classes.Add(value); break;
                case '#':
                    _id = _id is null ? value : throw new FormatException($"Multiple ids in selector '{whole}'");
                    break;
                case ':': AddState(value); break;
                default:
                    _type = _type is null ? value : throw new FormatException($"Malformed selector '{whole}'");
                    break;
            }
        }

        public Part Build(Combinator relation, StyleTransition? transition) =>
            new(_type, _id, [.. _classes], _state, [.. _modifiers], relation, transition);

        void AddState(string value)
        {
            var builtIn = BuiltInState(value);
            if (builtIn == StyleState.None)
            {
                _modifiers.Add(value);
            }
            else
            {
                _state |= builtIn;
            }
        }
    }

    /// <summary>Reads a name up to the next unescaped <c>.</c>, <c>#</c> or <c>:</c>, resolving its escapes.</summary>
    static string ReadName(string text, ref int i, string whole)
    {
        var start = i;
        while (i < text.Length && text[i] is not ('.' or '#' or ':'))
        {
            i += text[i] == '\\' ? 2 : 1;
        }

        var value = StyleValue.Unescape(text[start..Math.Min(i, text.Length)]);
        return value.Length > 0 ? value : throw new FormatException($"Malformed selector '{whole}'");
    }

    static StyleState BuiltInState(string name) => name.ToLowerInvariant() switch
    {
        "hover" => StyleState.Hover,
        "active" or "hold" or "pressed" => StyleState.Active,
        "focus" => StyleState.Focus,
        "disabled" => StyleState.Disabled,
        _ => StyleState.None,
    };

    static bool MatchesPart(Part part, in StyleTarget target) =>
        (target.State & part.State) == part.State
        && (part.Type is null or "*" || string.Equals(part.Type, target.Type, StringComparison.Ordinal))
        && (part.Id is null || string.Equals(part.Id, target.Id, StringComparison.Ordinal))
        && ContainsAll(part.Classes, target.Classes)
        && ContainsAll(part.Modifiers, target.Modifiers);

    // A part that requires nothing matches any target, including one without a list.
    static bool ContainsAll(string[] required, IReadOnlyList<string>? available) =>
        required.Length == 0
        || available is not null && required.All(item => available.Contains(item, StringComparer.Ordinal));

    static bool IsMisplacedChild(int partCount, Combinator relation) => partCount == 0 || relation == Combinator.Child;

    static bool IsComplete(int partCount, Combinator relation) => partCount > 0 && relation == Combinator.None;

    /// <summary>A part after a plain gap is a descendant of the one before it; any other relation stands.</summary>
    static Combinator Relate(int partCount, Combinator relation) =>
        partCount > 0 && relation == Combinator.None ? Combinator.Descendant : relation;

    /// <summary>Whether a character belongs to a token: anything but a space or a child marker, or any character inside an annotation.</summary>
    static bool IsTokenCharacter(char character, int depth) =>
        depth > 0 || (!char.IsWhiteSpace(character) && character != '>');

    static List<string> Tokenize(string text)
    {
        var tokens = new List<string>();
        var start = -1;
        var parentheses = 0;
        for (var i = 0; i < text.Length; i++)
        {
            parentheses = AnnotationDepth(text, i, parentheses);

            if (IsTokenCharacter(text[i], parentheses))
            {
                if (start < 0)
                {
                    start = i;
                }

                continue;
            }
            if (start >= 0) { tokens.Add(text[start..i]); start = -1; }
            if (text[i] == '>')
            {
                tokens.Add(">");
            }
        }
        if (parentheses != 0)
        {
            throw new FormatException($"Unbalanced transition annotation in '{text}'");
        }

        if (start >= 0)
        {
            tokens.Add(text[start..]);
        }

        return tokens;
    }

    static int AnnotationDepth(string text, int index, int depth)
    {
        if (text[index] == '(')
        {
            depth++;
        }
        else if (text[index] == ')')
        {
            depth--;
        }

        return depth < 0 ? throw new FormatException($"Unbalanced transition annotation in '{text}'") : depth;
    }

    static int PopCount(StyleState state)
    {
        var value = (int)state;
        var count = 0;
        while (value != 0) { count += value & 1; value >>= 1; }
        return count;
    }
}
