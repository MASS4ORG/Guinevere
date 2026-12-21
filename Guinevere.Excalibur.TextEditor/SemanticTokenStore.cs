namespace Guinevere;

/// <summary>
/// The semantic tokens of the document sorted by start, shifted along with edits until the provider reports again.
/// An edit drops the tokens it touches and moves the later ones in place, so an edit costs one pass over the tokens
/// after it and allocates nothing.
/// </summary>
sealed class SemanticTokenStore
{
    SemanticToken[] _tokens = [];
    int _count;

    /// <summary>Number of tokens held.</summary>
    internal int Count => _count;

    /// <summary>Replaces the tokens, dropping empty or out-of-range ones and sorting the rest by start.</summary>
    internal void Replace(IReadOnlyList<SemanticToken> tokens, int textLength)
    {
        var kept = new SemanticToken[tokens.Count];
        var count = 0;
        var sorted = true;
        foreach (var token in tokens)
        {
            if (token.Start < 0 || token.Length <= 0 || token.Start + token.Length > textLength
                || string.IsNullOrEmpty(token.Type))
            {
                continue;
            }

            sorted &= count == 0 || kept[count - 1].Start <= token.Start;
            kept[count++] = token;
        }

        if (!sorted)
        {
            Array.Sort(kept, 0, count, SemanticTokenComparer.Instance);
        }

        _tokens = kept;
        _count = count;
    }

    /// <summary>Forgets every token.</summary>
    internal void Clear()
    {
        _tokens = [];
        _count = 0;
    }

    /// <summary>The tokens starting inside a range of offsets.</summary>
    internal ReadOnlySpan<SemanticToken> InRange(int start, int end)
    {
        var low = 0;
        var high = _count;
        while (low < high)
        {
            var mid = (low + high) / 2;
            if (_tokens[mid].Start < start)
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }

        var last = low;
        while (last < _count && _tokens[last].Start < end)
        {
            last++;
        }

        return _tokens.AsSpan(low, last - low);
    }

    /// <summary>Applies sorted, non-overlapping edits of the previous version: touched tokens go, later ones move.</summary>
    internal void Shift(IReadOnlyList<TextEdit> edits)
    {
        if (_count == 0 || edits.Count == 0)
        {
            return;
        }

        var write = 0;
        var edit = 0;
        var shift = 0;
        for (var read = 0; read < _count; read++)
        {
            var token = _tokens[read];
            while (edit < edits.Count && edits[edit].End <= token.Start)
            {
                shift += edits[edit].Delta;
                edit++;
            }

            if (edit < edits.Count && edits[edit].Start < token.Start + token.Length)
            {
                continue;
            }

            _tokens[write++] = token with { Start = token.Start + shift };
        }

        _count = write;
    }

    sealed class SemanticTokenComparer : IComparer<SemanticToken>
    {
        internal static readonly SemanticTokenComparer Instance = new();

        public int Compare(SemanticToken x, SemanticToken y) => x.Start.CompareTo(y.Start);
    }
}
