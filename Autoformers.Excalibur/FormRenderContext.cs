namespace Autoformers;

/// <summary>
/// What a host supplies to draw forms: drawers, fold state and its own rules. Keep one per panel so fold state
/// persists across frames.
/// </summary>
public sealed partial class FormRenderContext
{
    internal HashSet<string> InitializedGroups { get; } = [];
    internal Dictionary<string, string> GroupTitles { get; } = [];
    internal Dictionary<string, (bool Value, FormField? Controller)> ToggleGroupValues { get; } =
        new(StringComparer.Ordinal);
    internal Dictionary<string, string> SelectedTabs { get; } = new(StringComparer.Ordinal);
    readonly Dictionary<string, float> _tabHeights = new(StringComparer.Ordinal);
    readonly Dictionary<string, float> _tabWidths = new(StringComparer.Ordinal);
    readonly Dictionary<string, HashSet<string>> _toggleSiblings = new(StringComparer.Ordinal);
    readonly Dictionary<string, string> _tabPassSelections = new(StringComparer.Ordinal);
    readonly Dictionary<string, FieldPassState> _fieldPassStates = new(StringComparer.Ordinal);
    readonly Dictionary<string, ButtonPassState> _buttonPassStates = new(StringComparer.Ordinal);
    readonly Dictionary<string, object?> _presented = new(StringComparer.Ordinal);
    readonly Dictionary<string, IReadOnlyList<FormValueOption>> _valueOptionSnapshots = new(StringComparer.Ordinal);
    readonly Dictionary<string, string> _delayedText = new(StringComparer.Ordinal);
    readonly HashSet<string> _seenFolds = new(StringComparer.Ordinal);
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

    /// <summary>Translates enum and button labels; null shows them as declared.</summary>
    public Func<string, string>? Translate { get; init; }

    /// <summary>
    /// Wraps each field a form layout draws, receiving the field, its id and the action that draws it, so a host can
    /// add marks or menus around a row. Null draws the field alone.
    /// </summary>
    [PublicAPI]
    public Action<Gui, FormField, string, Action>? FieldDecorator { get; init; }

    internal bool Modified(FormField field) => IsModified?.Invoke(field) == true;

    /// <summary>
    /// Folds a heading shut the first time this context sees it when it should start collapsed; later folding is the
    /// user's, so a heading the user opened stays open.
    /// </summary>
    internal void SeedFold(string id, bool expanded)
    {
        if (_seenFolds.Add(id) && !expanded)
        {
            Collapsed.Add(id);
        }
    }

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

    internal bool RequiredMissing(string id, FormField field, Pass pass) => RequiredResult(id, field, pass) is not null;

    /// <summary>The missing-value result for this frame, or null when the field has a value or no rule.</summary>
    internal FormValidationResult? RequiredResult(string id, FormField field, Pass pass)
    {
        TrackPass(pass);
        if (pass == Pass.Pass1Build)
        {
            CapturePassOne(id, field);
        }

        return _fieldPassStates.TryGetValue(id, out var state) ? state.Required : null;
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

    /// <summary>The tab a tab group shows: the one the user picked if it still exists, else the first. Read once in
    /// the build pass so both passes draw the same page.</summary>
    internal string SelectedTab(string id, IReadOnlyList<string> tabs, Pass pass)
    {
        TrackPass(pass);
        string Resolve() => SelectedTabs.TryGetValue(id, out var picked) && tabs.Contains(picked) ? picked : tabs[0];
        if (pass == Pass.Pass1Build)
        {
            _tabPassSelections[id] = Resolve();
        }

        return _tabPassSelections.TryGetValue(id, out var snapshot) ? snapshot : Resolve();
    }

    /// <summary>The tallest page height a fixed-height tab group has drawn.</summary>
    internal float TabHeight(string id) => _tabHeights.GetValueOrDefault(id);

    internal void RecordTabHeight(string id, float height) =>
        _tabHeights[id] = Math.Max(_tabHeights.GetValueOrDefault(id), height);

    /// <summary>The width a tab group had on its last drawn frame; 0 before it was drawn.</summary>
    internal float TabWidth(string id) => _tabWidths.GetValueOrDefault(id);

    internal void RecordTabWidth(string id, float width) => _tabWidths[id] = width;

    /// <summary>The ids of the toggle groups under one parent, so expanding one can collapse the others.</summary>
    internal ISet<string> ToggleSiblings(string parentId)
    {
        if (!_toggleSiblings.TryGetValue(parentId, out var siblings))
        {
            _toggleSiblings[parentId] = siblings = new HashSet<string>(StringComparer.Ordinal);
        }

        return siblings;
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
                validation.FirstOrDefault(static result => result.IsRequired));
        }
    }

    readonly record struct FieldPassState(bool Visible, bool ReadOnly,
        IReadOnlyList<FormValidationResult> ValidationResults, FormValidationResult? Required);

    readonly record struct ButtonPassState(bool Visible, bool Enabled);
}
