namespace Autoformers;

/// <summary>
/// What a host supplies to draw forms: drawers, fold state and its own rules. Keep one per panel so fold state
/// persists across frames.
/// </summary>
public sealed class FormRenderContext
{
    internal HashSet<string> InitializedGroups { get; } = [];
    internal Dictionary<string, string> GroupTitles { get; } = [];
    internal Dictionary<string, (bool Value, FormField? Controller)> ToggleGroupValues { get; } =
        new(StringComparer.Ordinal);
    internal Dictionary<string, string> SelectedTabs { get; } = new(StringComparer.Ordinal);
    readonly Dictionary<string, string> _tabPassSelections = new(StringComparer.Ordinal);
    readonly Dictionary<string, FieldPassState> _fieldPassStates = new(StringComparer.Ordinal);
    readonly Dictionary<string, ButtonPassState> _buttonPassStates = new(StringComparer.Ordinal);
    readonly Dictionary<string, object?> _presented = new(StringComparer.Ordinal);
    readonly Dictionary<string, IReadOnlyList<FormValueOption>> _valueOptionSnapshots = new(StringComparer.Ordinal);
    readonly Dictionary<string, string> _delayedText = new(StringComparer.Ordinal);
    Pass? _lastPass;
    /// <summary>The drawer scope fields are dispatched through.</summary>
    public FormDrawers Drawers { get; init; } = FormDrawers.Default;

    /// <summary>Ids of the collection and nested-object headings the user has folded shut.</summary>
    public ISet<string> Collapsed { get; init; } = new HashSet<string>();

    /// <summary>The page each paged collection shows, by collection id; clamped to the pages that exist.</summary>
    public IDictionary<string, int> Pages { get; init; } = new Dictionary<string, int>();

    /// <summary>
    /// Whether a value of the given type may be expanded in place as a nested form, on top of the built-in rule
    /// (not primitive, enum, string, decimal or a System type, and has editable members). Null allows all.
    /// </summary>
    public Func<Type, bool>? CanInline { get; init; }

    /// <summary>Whether a field differs from its source, drawn as a bold label and an accent margin bar.</summary>
    public Func<FormField, bool>? IsModified { get; init; }

    /// <summary>Translates enum labels; null shows them as declared.</summary>
    public Func<string, string>? Translate { get; init; }

    internal bool Modified(FormField field) => IsModified?.Invoke(field) == true;

    internal string DelayedText(string id, string value)
    {
        if (!_delayedText.TryGetValue(id, out var text))
        {
            _delayedText[id] = text = value;
        }

        return text;
    }

    internal void SetDelayedText(string id, string value) => _delayedText[id] = value;

    internal bool IsVisible(string id, FormField field, Pass pass)
    {
        TrackPass(pass);
        if (pass == Pass.Pass1Build)
        {
            CapturePassOne(id, field);
            return _fieldPassStates[id].Visible;
        }

        return _fieldPassStates.TryGetValue(id, out var state) ? state.Visible : field.IsVisible;
    }

    internal IReadOnlyList<FormValidationResult> ValidationResults(string id, FormField field, Pass pass)
    {
        TrackPass(pass);
        if (pass == Pass.Pass1Build)
        {
            CapturePassOne(id, field);
        }

        return _fieldPassStates.TryGetValue(id, out var state) ? state.ValidationResults : [];
    }

    internal bool RequiredMissing(string id, FormField field, Pass pass)
    {
        TrackPass(pass);
        if (pass == Pass.Pass1Build)
        {
            CapturePassOne(id, field);
        }

        return _fieldPassStates.TryGetValue(id, out var state) && state.RequiredMissing;
    }

    internal bool IsReadOnly(string id, FormField field, Pass pass)
    {
        TrackPass(pass);
        if (ToggleGroupValues.Any(entry => !entry.Value.Value
            && id.StartsWith(entry.Key + "/", StringComparison.Ordinal)
            && field.Name != entry.Value.Controller?.Name))
        {
            return true;
        }

        if (pass == Pass.Pass1Build)
        {
            CapturePassOne(id, field);
            return _fieldPassStates[id].ReadOnly;
        }

        return _fieldPassStates.TryGetValue(id, out var state) ? state.ReadOnly : field.IsReadOnly;
    }

    /// <summary>Whether a button is drawn this frame, read once in the build pass so both passes agree.</summary>
    internal bool ButtonVisible(string id, Button button, Pass pass) => ButtonState(id, button, pass).Visible;

    /// <summary>Whether a button accepts clicks this frame, read once in the build pass so both passes agree.</summary>
    internal bool ButtonEnabled(string id, Button button, Pass pass) => ButtonState(id, button, pass).Enabled;

    ButtonPassState ButtonState(string id, Button button, Pass pass)
    {
        TrackPass(pass);
        if (pass == Pass.Pass1Build && !_buttonPassStates.ContainsKey(id))
        {
            _buttonPassStates[id] = new ButtonPassState(button.IsVisible, button.IsEnabled);
        }

        return _buttonPassStates.TryGetValue(id, out var state)
            ? state
            : new ButtonPassState(button.IsVisible, button.IsEnabled);
    }

    internal void TrackPass(Pass pass)
    {
        if (pass == Pass.Pass1Build && _lastPass != pass)
        {
            _fieldPassStates.Clear();
            _buttonPassStates.Clear();
            _presented.Clear();
            _valueOptionSnapshots.Clear();
            _tabPassSelections.Clear();
            ToggleGroupValues.Clear();
        }

        _lastPass = pass;
    }

    internal bool PresentationCondition(string id, Pass pass, Func<bool> evaluate) => Presented(id, pass, evaluate);

    /// <summary>
    /// A presentation value read once per frame: the build pass evaluates it and the render pass reuses that result,
    /// so anything that changes a node's shape is the same in both passes even if the owner changes between them.
    /// </summary>
    internal T Presented<T>(string key, Pass pass, Func<T> evaluate)
    {
        TrackPass(pass);
        if (pass == Pass.Pass1Build && !_presented.ContainsKey(key))
        {
            _presented[key] = evaluate();
        }

        return _presented.TryGetValue(key, out var value) ? (T)value! : evaluate();
    }

    internal bool TabSelected(string id, string tab, Pass pass)
    {
        TrackPass(pass);
        if (pass == Pass.Pass1Build)
        {
            if (!SelectedTabs.TryGetValue(id, out var selected))
            {
                SelectedTabs[id] = selected = tab;
            }

            _tabPassSelections[id] = selected;
        }

        return _tabPassSelections.TryGetValue(id, out var snapshot)
            ? string.Equals(snapshot, tab, StringComparison.Ordinal)
            : SelectedTabs.TryGetValue(id, out var current) && string.Equals(current, tab, StringComparison.Ordinal);
    }

    internal IReadOnlyList<FormValueOption> ValueOptions(string id, FormField field, Pass pass)
    {
        TrackPass(pass);
        if (pass == Pass.Pass1Build)
        {
            if (!_valueOptionSnapshots.TryGetValue(id, out var options))
            {
                options = field.ValueOptions();
                _valueOptionSnapshots[id] = options;
            }

            return options;
        }

        return _valueOptionSnapshots.TryGetValue(id, out var snapshot) ? snapshot : [];
    }

    void CapturePassOne(string id, FormField field)
    {
        if (!_fieldPassStates.ContainsKey(id))
        {
            var visible = field.IsVisible;
            var validation = visible ? field.Validate() : Array.Empty<FormValidationResult>();
            var results = validation.Where(static result => !result.IsRequired).ToArray();
            _fieldPassStates[id] = new FieldPassState(visible, field.IsReadOnly, results,
                validation.Any(static result => result.IsRequired));
        }
    }

    readonly record struct FieldPassState(bool Visible, bool ReadOnly,
        IReadOnlyList<FormValidationResult> ValidationResults, bool RequiredMissing);

    readonly record struct ButtonPassState(bool Visible, bool Enabled);
}
