using System.Text.RegularExpressions;
using Guinevere;

namespace Controls01;

/// <summary>Toy GLSL language features for the editor demo: small providers over the text, with no language server.</summary>
public abstract partial class Program
{
    static readonly Dictionary<string, string> ShaderSignatures = new()
    {
        ["circle"] = "float circle(vec2 point, float radius)",
        ["mix"] = "genType mix(genType x, genType y, genType a)",
        ["smoothstep"] = "float smoothstep(float edge0, float edge1, float x)",
        ["length"] = "float length(genType v)",
        ["sin"] = "float sin(float angle)",
    };

    static readonly Regex Declaration = new(@"\b(?:uniform\s+|out\s+)?(?:float|int|bool|void|vec[234])\s+(\w+)",
        RegexOptions.Compiled);

    static string _navigationStatus = "";

    /// <summary>The last navigation or rename the demo handled, for the status line.</summary>
    static string NavigationStatus => _navigationStatus;

    /// <summary>The demo's language: the shader highlighter and linter plus every optional provider.</summary>
    static LanguageServices ShaderLanguage() => LanguageServices.ForLanguage("glsl") with
    {
        Diagnostics = new ShaderLinter(),
        Hover = new ShaderHover(),
        SignatureHelp = new ShaderSignatureHelp(),
        SemanticTokens = new ShaderSemantics(),
        InlayHints = new ShaderInlayHints(),
        CodeActions = new ShaderActions(),
        Highlights = new ShaderHighlights(),
        Rename = new ShaderRename(),
    };

    /// <summary>Handles what the editor asks of its host: navigation, quick fixes and renames.</summary>
    static void WireShaderEditor(TextEditorState editor)
    {
        editor.NavigationRequested += request => Navigate(editor, request);
        editor.CodeActionChosen += action =>
        {
            if (action.Tag is TextEdit edit)
            {
                editor.ApplyEdits([edit], action.Title);
            }
        };
        editor.RenameRequested += request =>
        {
            var text = editor.Text;
            var (start, end) = TextNavigation.WordAt(editor.Document.Buffer, request.Offset);
            var edits = WordOccurrences(text, text[start..end]).Select(range =>
                new TextEdit(range.Start, range.Length, request.NewName)).ToList();
            editor.ApplyEdits(edits, "Rename");
            _navigationStatus = $"renamed {edits.Count} occurrence(s)";
        };
    }

    static void Navigate(TextEditorState editor, NavigationRequest request)
    {
        var buffer = editor.Document.Buffer;
        var (start, end) = TextNavigation.WordAt(buffer, request.Offset);
        var word = buffer.GetText(start, end - start);
        if (word.Length == 0)
        {
            return;
        }

        if (request.Kind == NavigationKind.References)
        {
            editor.RevealOffset(request.Offset);
            editor.Execute("selectAllOccurrences");
            _navigationStatus = $"{editor.Document.Selections.Count} reference(s) to {word}";
            return;
        }

        var declaration = Declaration.Matches(editor.Text).FirstOrDefault(match => match.Groups[1].Value == word);
        _navigationStatus = declaration is null
            ? $"{request.Kind}: {word} is not declared here"
            : $"{request.Kind}: {word} at line {buffer.LineOf(declaration.Groups[1].Index) + 1}";
        if (declaration is not null)
        {
            editor.RevealOffset(declaration.Groups[1].Index);
        }
    }

    /// <summary>The start and length of every whole-word occurrence of a word.</summary>
    static IEnumerable<(int Start, int Length)> WordOccurrences(string text, string word) =>
        word.Length == 0
            ? []
            : Regex.Matches(text, $@"\b{Regex.Escape(word)}\b").Select(static match => (match.Index, match.Length));

    /// <summary>The name of the call around an offset and the index of the argument it is in, or null outside a call.</summary>
    static (string Name, int Argument)? CallAt(string text, int offset)
    {
        var depth = 0;
        var argument = 0;
        for (var i = Math.Min(offset, text.Length) - 1; i >= 0; i--)
        {
            switch (text[i])
            {
                case ')':
                    depth++;
                    break;
                case ',' when depth == 0:
                    argument++;
                    break;
                case '(' when depth > 0:
                    depth--;
                    break;
                case '(':
                    var name = Regex.Match(text[..i], @"(\w+)\s*$");
                    return name.Success ? (name.Groups[1].Value, argument) : null;
            }
        }

        return null;
    }

    /// <summary>Whether an opening parenthesis follows an offset, so the name before it is a call or declaration.</summary>
    static bool CallsAt(string text, int offset)
    {
        var rest = text.AsSpan(offset).TrimStart(' ');
        return rest.Length > 0 && rest[0] == '(';
    }

    /// <summary>The parameters of a signature label as ranges of it.</summary>
    static ParameterInfo[] ParametersOf(string label)
    {
        var parameters = new List<ParameterInfo>();
        var start = label.IndexOf('(') + 1;
        foreach (var part in label[start..^1].Split(", "))
        {
            parameters.Add(new ParameterInfo(start, part.Length, $"The `{part.Split(' ')[^1]}` argument."));
            start += part.Length + 2;
        }

        return [.. parameters];
    }

    sealed class ShaderSignatureHelp : ISignatureHelpProvider
    {
        public IReadOnlyList<char> TriggerCharacters => ['('];

        public IReadOnlyList<char> RetriggerCharacters => [','];

        public Task<SignatureHelp?> GetSignatureHelpAsync(TextSnapshot snapshot, int offset,
            SignatureHelpTrigger trigger, CancellationToken cancellation)
        {
            var text = snapshot.Buffer.Text;
            if (CallAt(text, offset) is not { } call || !ShaderSignatures.TryGetValue(call.Name, out var label))
            {
                return Task.FromResult<SignatureHelp?>(null);
            }

            var signature = new SignatureInfo(label, ShaderDocs.GetValueOrDefault(call.Name), ParametersOf(label));
            return Task.FromResult<SignatureHelp?>(new SignatureHelp([signature], 0, call.Argument));
        }
    }

    sealed class ShaderSemantics : ISemanticTokensProvider
    {
        public Task<IReadOnlyList<SemanticToken>> GetTokensAsync(TextSnapshot snapshot, CancellationToken cancellation) =>
            Task.Run<IReadOnlyList<SemanticToken>>(() =>
            {
                var text = snapshot.Buffer.Length > 200_000 ? "" : snapshot.Buffer.Text;
                var names = Declaration.Matches(text).Select(static match => match.Groups[1].Value).ToHashSet();
                var uniforms = Regex.Matches(text, @"\buniform\s+\w+\s+(\w+)").Select(static match => match.Groups[1].Value)
                    .ToHashSet();
                return [.. Regex.Matches(text, @"\b[A-Za-z_]\w*\b").Where(match => names.Contains(match.Value))
                    .Select(match => new SemanticToken(match.Index, match.Length,
                        CallsAt(text, match.Index + match.Length) ? "function" : "variable",
                        uniforms.Contains(match.Value) ? ["readonly"] : null))];
            }, cancellation);
    }

    sealed class ShaderInlayHints : IInlayHintsProvider
    {
        public Task<IReadOnlyList<InlayHint>> GetInlayHintsAsync(TextSnapshot snapshot, int startOffset, int endOffset,
            CancellationToken cancellation) => Task.Run<IReadOnlyList<InlayHint>>(() =>
        {
            var text = snapshot.Buffer.Text;
            var hints = new List<InlayHint>();
            foreach (Match call in Regex.Matches(text[startOffset..endOffset], @"\b(\w+)\s*\("))
            {
                if (ShaderSignatures.TryGetValue(call.Groups[1].Value, out var label))
                {
                    AddArgumentHints(text, startOffset + call.Index + call.Length, ParametersOf(label), label, hints);
                }
            }

            return hints;
        }, cancellation);

        static void AddArgumentHints(string text, int from, ParameterInfo[] parameters, string label,
            List<InlayHint> hints)
        {
            var depth = 0;
            var argument = 0;
            var atStart = true;
            for (var i = from; i < text.Length && depth >= 0 && argument < parameters.Length; i++)
            {
                if (atStart && !char.IsWhiteSpace(text[i]))
                {
                    var parameter = label.Substring(parameters[argument].LabelStart, parameters[argument].LabelLength);
                    hints.Add(new InlayHint(i, parameter.Split(' ')[^1] + ":", InlayHintKind.Parameter,
                        PaddingRight: true));
                    atStart = false;
                }

                depth += text[i] == '(' ? 1 : text[i] == ')' ? -1 : 0;
                if (text[i] == ',' && depth == 0)
                {
                    argument++;
                    atStart = true;
                }
            }
        }
    }

    sealed class ShaderActions : ICodeActionProvider
    {
        public Task<IReadOnlyList<CodeActionItem>> GetCodeActionsAsync(TextSnapshot snapshot, int start, int length,
            IReadOnlyList<TextDiagnostic> diagnostics, CancellationToken cancellation)
        {
            var actions = diagnostics.Select(static diagnostic => new CodeActionItem(
                $"Write {diagnostic.Message.Split('`')[1]} as a float", "quickfix", true,
                new TextEdit(diagnostic.Start + diagnostic.Length, 0, ".0"))).ToList();
            var buffer = snapshot.Buffer;
            var line = buffer.LineOf(start);
            if (buffer.LineLength(line) > 0 && !buffer.Line(line).TrimStart().StartsWith("//", StringComparison.Ordinal))
            {
                actions.Add(new CodeActionItem("Comment out this line", "refactor", false,
                    new TextEdit(buffer.LineStart(line), 0, "// ")));
            }

            return Task.FromResult<IReadOnlyList<CodeActionItem>>(actions);
        }
    }

    sealed class ShaderHighlights : IDocumentHighlightProvider
    {
        public Task<IReadOnlyList<DocumentHighlight>> GetHighlightsAsync(TextSnapshot snapshot, int offset,
            CancellationToken cancellation)
        {
            var buffer = snapshot.Buffer;
            var (start, end) = TextNavigation.WordAt(buffer, offset);
            var text = buffer.Text;
            var highlights = WordOccurrences(text, buffer.GetText(start, end - start)).Select(range =>
                new DocumentHighlight(range.Start, range.Length, WritesAt(text, range.Start + range.Length)
                    ? DocumentHighlightKind.Write
                    : DocumentHighlightKind.Read)).ToList();
            return Task.FromResult<IReadOnlyList<DocumentHighlight>>(highlights);
        }

        static bool WritesAt(string text, int after)
        {
            var rest = text.AsSpan(after).TrimStart(' ');
            return rest.Length > 0 && rest[0] == '=' && !(rest.Length > 1 && rest[1] == '=');
        }
    }

    sealed class ShaderRename : IRenameProvider
    {
        public Task<RenameTarget?> PrepareAsync(TextSnapshot snapshot, int offset, CancellationToken cancellation)
        {
            var (start, end) = TextNavigation.WordAt(snapshot.Buffer, offset);
            var word = snapshot.Buffer.GetText(start, end - start);
            var declared = Declaration.Matches(snapshot.Buffer.Text).Any(match => match.Groups[1].Value == word);
            return Task.FromResult<RenameTarget?>(declared ? new RenameTarget(start, end - start, word) : null);
        }
    }
}
