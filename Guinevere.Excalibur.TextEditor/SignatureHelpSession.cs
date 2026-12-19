namespace Guinevere;

/// <summary>Open signature help: the provider's signatures, the one shown and the parameter the caret is on.</summary>
public sealed class SignatureHelpSession
{
    internal SignatureHelpSession(SignatureHelp help, int callStart)
    {
        Signatures = help.Signatures;
        ActiveSignature = Math.Clamp(help.ActiveSignature, 0, help.Signatures.Count - 1);
        ActiveParameter = Math.Max(0, help.ActiveParameter);
        CallStart = callStart;
    }

    /// <summary>The candidate signatures, such as the overloads of a method.</summary>
    public IReadOnlyList<SignatureInfo> Signatures { get; private set; }

    /// <summary>Index of the signature shown.</summary>
    public int ActiveSignature { get; private set; }

    /// <summary>Index of the parameter the caret is on.</summary>
    public int ActiveParameter { get; private set; }

    /// <summary>The signature shown.</summary>
    public SignatureInfo Signature => Signatures[ActiveSignature];

    /// <summary>Offset of the bracket opening the call, or -1 when none was found.</summary>
    internal int CallStart { get; private set; }

    /// <summary>The version and caret the help was last asked about, so it is asked again only after a change.</summary>
    internal (int Version, int Caret) AskedAt { get; set; } = (-1, -1);

    /// <summary>Moves the shown signature, wrapping around the list.</summary>
    internal void MoveSignature(int delta) =>
        ActiveSignature = ((ActiveSignature + delta) % Signatures.Count + Signatures.Count) % Signatures.Count;

    /// <summary>
    /// Takes a newer answer for the same call. The signature the user cycled to stays when the provider offers the
    /// same candidates again.
    /// </summary>
    internal void Update(SignatureHelp help)
    {
        var same = help.Signatures.Count == Signatures.Count
            && help.Signatures.Select(static signature => signature.Label)
                .SequenceEqual(Signatures.Select(static signature => signature.Label), StringComparer.Ordinal);
        Signatures = help.Signatures;
        ActiveParameter = Math.Max(0, help.ActiveParameter);
        ActiveSignature = same ? ActiveSignature : Math.Clamp(help.ActiveSignature, 0, help.Signatures.Count - 1);
    }

    /// <summary>Moves the call's opening bracket through edits of the previous version.</summary>
    internal void Shift(IReadOnlyList<TextEdit> edits)
    {
        if (CallStart >= 0)
        {
            CallStart = TextEdit.Map(CallStart, edits);
        }
    }
}
