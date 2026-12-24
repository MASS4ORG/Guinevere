using System.Text.RegularExpressions;

namespace Guinevere;

/// <summary>Helpers shared by the line tokenizers.</summary>
static class SyntaxScan
{
    /// <summary>The length of a <c>\G</c>-anchored match at an offset, or zero.</summary>
    public static int LengthAt(this Regex regex, ReadOnlySpan<char> line, int i)
    {
        var matches = regex.EnumerateMatches(line, i);
        return matches.MoveNext() ? matches.Current.Length : 0;
    }

    /// <summary>Appends a token and returns the offset after it.</summary>
    public static int Emit(this List<SyntaxToken> tokens, int start, int length, SyntaxKind kind)
    {
        if (length > 0 && kind != SyntaxKind.Plain)
        {
            tokens.Add(new SyntaxToken(start, length, kind));
        }

        return start + length;
    }
}
