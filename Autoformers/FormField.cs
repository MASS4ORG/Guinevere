using System.Globalization;

namespace Autoformers;

/// <summary>
/// One editable value of an object, described without reference to any UI toolkit: what it is called,
/// what type it holds, and how to read and write it. Usually a reflected member, but a collection's
/// element is the same thing seen through an index or a key.
/// </summary>
public sealed partial class FormField
{
    readonly MemberMetadata? _metadata;
    readonly MinValueAttribute? _minimum;
    readonly Exception? _minimumFailure;
    readonly MaxValueAttribute? _maximum;
    readonly Exception? _maximumFailure;
    readonly RequiredAttribute? _required;
    readonly Func<object?> _read;
    readonly Func<object?, bool> _write;
    readonly Action<object>? _mutationNotifier;
    readonly Action<object?, object?>? _valueChanged;
    readonly Action<object, CollectionChange>? _collectionChanged;
    readonly Action<object, CollectionChange>? _collectionChanging;
    readonly bool _forcedReadOnly;
    Func<object, bool>? _visibilityCondition;
    Func<object, bool>? _enabledCondition;
    List<(Func<object, object?, bool> IsValid, string Message, string Name, ValidationSeverity Severity)>? _validators;
    List<string>? _validatorFailures;
    object? _pendingValue;
    bool _hasPendingValue;
    readonly Dictionary<CollectionEntryKey, (FormField Field, object? Value)> _pendingCollectionEntries = [];

    FormField(MemberMetadata metadata, object target, FormOptions options)
    {
        _metadata = metadata;
        Options = options;
        _mutationNotifier = options.MutationNotifier;
        _forcedReadOnly = options.ReadOnly;

        Target = target;
        Name = metadata.Member.Name;
        Label = metadata.Label;
        ValueType = metadata.ValueType;
        BindInlineButtons(metadata, target, options);
        _minimum = metadata.GetAttribute<MinValueAttribute>();
        _minimumFailure = _minimum is null ? null : NumericMinimum.Incompatibility(ValueType, _minimum,
            metadata.GetAttribute<RangeAttribute>() is { } range ? (range.Min, range.Max) : null);
        _maximum = metadata.GetAttribute<MaxValueAttribute>();
        _required = metadata.GetAttribute<RequiredAttribute>();
        _maximumFailure = _maximum is null ? null : NumericMinimum.MaximumIncompatibility(ValueType, _maximum,
            metadata.GetAttribute<RangeAttribute>() is { } maximumRange ? (maximumRange.Min, maximumRange.Max) : null);
        _maximumFailure ??= BoundsOrderFailure(_minimum, _maximum);
        if (_minimumFailure is { } minimumFailure)
        {
            options.Report(FormFailureKind.Validation, target, Name, minimumFailure);
        }
        if (_maximumFailure is { } maximumFailure)
        {
            options.Report(FormFailureKind.Validation, target, Name, maximumFailure);
        }

        _read = () =>
        {
            try { return metadata.GetValue(target); }
            catch (Exception ex)
            {
                options.Report(FormFailureKind.Read, target, Name, ex);
                return null;
            }
        };
        _valueChanged = BindValueChanged(metadata, target, options);
        _collectionChanged = BindCollectionChanged(metadata, target, options);
        _collectionChanging = BindCollectionChanged(metadata, target, options, before: true);

        _write = value => MemberWriter.TrySet(metadata, target, value, options, _valueChanged);

        BindValueDropdown(metadata, target, options);
        _typeProvider = BindTypeProvider(metadata, target, options);
        BindConditions(metadata, target, options);
        BindPathValidation(metadata, target, options);
    }

    static Exception? BoundsOrderFailure(MinValueAttribute? minimum, MaxValueAttribute? maximum) =>
        minimum is not null && maximum is not null && maximum.Maximum < minimum.Minimum
            ? new InvalidOperationException($"MaxValue {maximum.Maximum} is below MinValue {minimum.Minimum}.")
            : null;

    static Func<object, IEnumerable<Type>>? BindTypeProvider(MemberMetadata metadata, object target, FormOptions options)
    {
        if (metadata.GetAttribute<TypeFilterAttribute>()?.ProviderName is { } typeProviderName)
        {
            if (TypeFilterResolver.TryBind(target.GetType(), typeProviderName, out var provider,
                    out var providerFailure))
            {
                return provider;
            }
            else
            {
                options.Report(FormFailureKind.Read, target, typeProviderName, providerFailure!);
            }
        }
        return null;
    }

    void BindPathValidation(MemberMetadata metadata, object target, FormOptions options)
    {
        BindPathValidation(metadata.GetAttribute<FilePathAttribute>(), metadata.GetAttribute<FolderPathAttribute>());
    }

    internal void BindPathValidation(FilePathAttribute? file, FolderPathAttribute? folder)
    {
        var target = Target;
        var options = Options;
        if (!RequiresExistingPath(file, folder))
        {
            return;
        }

        var parent = file?.ParentFolder ?? folder?.ParentFolder;
        var isFolder = folder?.RequireExistingPath == true;
        AddValidator((_, value) => ExistingPath(value, target, parent, isFolder, options),
            $"{Label} must exist", "RequireExistingPath", ValidationSeverity.Error);
    }

    static bool RequiresExistingPath(FilePathAttribute? file, FolderPathAttribute? folder) =>
        file?.RequireExistingPath == true || folder?.RequireExistingPath == true;

    static bool ExistingPath(object? value, object target, string? parent, bool isFolder, FormOptions options)
    {
        if (value is not string { Length: > 0 } path)
        {
            return false;
        }
        var current = ResolvePathParent(target, parent) ?? Environment.CurrentDirectory;
        var candidate = Path.IsPathRooted(path) ? path : Path.Combine(current, path);
        return options.PathExists?.Invoke(candidate, isFolder)
            ?? (isFolder ? Directory.Exists(candidate) : File.Exists(candidate));
    }

    static string? ResolvePathParent(object target, string? parent)
    {
        if (string.IsNullOrWhiteSpace(parent))
        {
            return null;
        }
        if (parent[0] != '$')
        {
            return parent;
        }
        var member = target.GetType().GetMember(parent[1..], BindingFlags.Instance | BindingFlags.Public
            | BindingFlags.NonPublic).FirstOrDefault(static item => item is FieldInfo or PropertyInfo);
        return member switch
        {
            FieldInfo field => field.GetValue(target) as string,
            PropertyInfo property when property.GetIndexParameters().Length == 0 => property.GetValue(target) as string,
            _ => null,
        };
    }

    Action<object?, object?>? BindValueChanged(MemberMetadata metadata, object target, FormOptions options)
    {
        if (metadata.GetAttribute<OnValueChangedAttribute>() is not { } attribute)
        {
            return null;
        }

        if (CallbackResolver.TryBind(target.GetType(), ValueType, attribute.MethodName, out var callback,
                out var failure))
        {
            return (oldValue, newValue) => InvokeValueChanged(callback, target, options, Name,
                oldValue, newValue);
        }
        options.Report(FormFailureKind.Callback, target, Name, failure!);
        return null;
    }

    Action<object, CollectionChange>? BindCollectionChanged(MemberMetadata metadata, object target,
        FormOptions options, bool before = false)
    {
        if (metadata.GetAttribute<OnCollectionChangedAttribute>() is not { } attribute)
        {
            return null;
        }

        var name = before ? attribute.Before : attribute.MethodName;
        if (name is null)
        {
            return null;
        }
        if (CallbackResolver.TryBindCollection(target.GetType(), ValueType, name, out var callback,
                out var failure))
        {
            return (owner, change) =>
            {
                try { callback(owner, change, GetValue()); }
                catch (Exception ex) { options.Report(FormFailureKind.Callback, target, Name, ex); }
            };
        }
        options.Report(FormFailureKind.Callback, target, Name, failure!);
        return null;
    }

    /// <summary>
    /// Creates a field over an accessor pair rather than a member, which is how a list entry or a
    /// dictionary value is edited: it belongs to no <see cref="MemberInfo"/>, but reads and writes
    /// exactly like one.
    /// </summary>
    internal FormField(string name, Type valueType, object target, Func<object?> read,
        Func<object?, bool> write, Action<object>? mutationNotifier, bool isReadOnly)
    {
        _read = read;
        _write = write;
        _mutationNotifier = mutationNotifier;
        _forcedReadOnly = isReadOnly;
        _minimum = null;
        _minimumFailure = null;

        Target = target;
        Name = name;
        Label = name;
        ValueType = valueType;
    }

    /// <summary>The object this value belongs to.</summary>
    public object Target { get; }

    /// <summary>The member's name, or the element's index or key.</summary>
    public string Name { get; }

    /// <summary>For a list element, the name of the list member it belongs to; otherwise null.</summary>
    public string? CollectionMember { get; init; }

    /// <summary>For a list element, its index in <see cref="CollectionMember"/>; otherwise -1.</summary>
    public int CollectionIndex { get; init; } = -1;

    /// <summary>Why this field refuses a value before any write, or null; a list element uses it to stay unique.</summary>
    internal Func<object?, string?>? Refusal { get; init; }

    internal Action<object?>? StageWriter { get; set; }

    internal Attribute? CollectionPathAttribute { get; set; }

    /// <summary>The policy this field was built under; entries of a collection inherit their owner's.</summary>
    public FormOptions Options { get; internal init; } = FormOptions.Default;

    /// <summary>The display label from metadata or the field name.</summary>
    public string Label { get; internal set; }

    /// <summary>The type the value holds, which selects the drawer.</summary>
    public Type ValueType { get; }

    /// <summary>Cached metadata for a reflected member; null for collection entries.</summary>
    public MemberMetadata? Metadata => _metadata;

    /// <summary>Creates a field over a reflected field or property of <paramref name="target"/>.</summary>
    /// <param name="member">The field or property.</param>
    /// <param name="target">The object holding the member.</param>
    /// <param name="options">The consumer's policy; <see cref="FormOptions.Default"/> when null.</param>
    public static FormField ForMember(MemberInfo member, object target, FormOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(target);
        return new FormField(MemberMetadata.For(member), target, options ?? FormOptions.Default);
    }

    /// <summary>Reads the current value.</summary>
    public object? GetValue() => _hasPendingValue ? _pendingValue : _read();

    /// <summary>Creates a calculated display field without adding a member to the inspected type.</summary>
    public static FormField Display<T>(string label, object target, Func<T> read) =>
        new(label, typeof(T), target, () => read(), _ => false, null, isReadOnly: true);

    /// <summary>
    /// Writes a value, notifying the consumer that the target changed so dirty state and any live views
    /// follow.
    /// </summary>
    /// <param name="value">The value to write.</param>
    /// <returns>True if the write succeeded.</returns>
    public bool SetValue(object? value)
    {
        if (IsReadOnly || _minimumFailure is not null || _maximumFailure is not null)
        {
            return false;
        }

        if (!TryPrepareNumericCandidate(value, out var candidate))
        {
            return SetValidatedValue(candidate);
        }

        return SetValidatedValue(ClampNumericCandidate(candidate!));
    }

    bool TryPrepareNumericCandidate(object? value, out object? candidate)
    {
        candidate = value;
        if (value is null || _minimum is null && _maximum is null
            || !TryConvertNumericCandidate(value, out var converted))
        {
            return false;
        }

        candidate = converted;
        return true;
    }

    bool TryConvertNumericCandidate(object value, out object converted)
    {
        var valueType = Nullable.GetUnderlyingType(ValueType) ?? ValueType;
        if (value.GetType() == valueType)
        {
            converted = value;
            return true;
        }

        try
        {
            converted = Convert.ChangeType(value, valueType, CultureInfo.InvariantCulture);
            return true;
        }
        catch (Exception)
        {
            converted = value;
            return false;
        }
    }

    object ClampNumericCandidate(object value)
    {
        if (_minimum is not null)
        {
            value = NumericMinimum.Clamp(value, ValueType, _minimum, Range);
        }
        return _maximum is null ? value : NumericMinimum.ClampMaximum(value, ValueType, _maximum, Range);
    }

    bool SetValidatedValue(object? value)
    {
        if (_sources is { } sources && Options.ValidationPolicy == FormValidationPolicy.RejectInvalid
            && sources.Any(source => source.HasInvalidCandidate(value)))
        {
            return false;
        }

        if (Options.ValidationPolicy == FormValidationPolicy.StageUntilCommit)
        {
            return StageValue(value);
        }

        if (Options.ValidationPolicy == FormValidationPolicy.RejectInvalid && HasInvalidCandidate(value))
        {
            return false;
        }

        return _write(value);
    }

    bool StageValue(object? value)
    {
        if (_sources is { } sources)
        {
            StageSources(sources, value);
            return true;
        }

        if (StageWriter is { } stageWriter) { stageWriter(value); }
        else
        {
            _pendingValue = value;
            _hasPendingValue = true;
        }
        return true;
    }

    static void StageSources(IReadOnlyList<FormField> sources, object? value)
    {
        if (sources.All(static source => source.StageWriter is not null))
        {
            foreach (var source in sources) { source.StageWriter!(value); }
            return;
        }

        foreach (var source in sources)
        {
            source._pendingValue = value;
            source._hasPendingValue = true;
        }
    }

    bool HasInvalidCandidate(object? value)
    {
        if (_required is not null && IsRequiredMissing(value))
        {
            return true;
        }

        return HasValidatorResolutionFailure() || HasInvalidValidatorCandidate(value);
    }

    bool HasValidatorResolutionFailure() => _validatorFailures is { Count: > 0 };

    bool HasInvalidValidatorCandidate(object? value)
    {
        if (_validators is null)
        {
            return false;
        }

        foreach (var (isValid, _, _, _) in _validators)
        {
            try
            {
                if (!isValid(Target, value))
                {
                    return true;
                }
            }
            catch (Exception ex)
            {
                Options.Report(FormFailureKind.Validation, Target, Name, ex);
                return true;
            }
        }
        return false;
    }

    /// <summary>Applies this field's staged value when it passes validation.</summary>
    [PublicAPI]
    public bool Commit()
    {
        if (_sources is { } sources)
        {
            return CommitSources(sources);
        }

        if (HasPendingCollectionEntries()) { return CommitCollectionEntries(); }

        if (!_hasPendingValue)
        {
            return false;
        }

        if (HasInvalidCandidate(_pendingValue))
        {
            return false;
        }

        var pending = _pendingValue;
        if (!_write(pending))
        {
            return false;
        }

        _pendingValue = null;
        _hasPendingValue = false;
        return true;
    }

    bool CommitSources(IReadOnlyList<FormField> sources)
    {
        var staged = sources.SelectMany(static source => source.PendingChanges()).ToArray();
        if (!TryApplyStaged(staged)) { return false; }
        foreach (var source in sources) { source.ClearPendingChanges(); }
        return true;
    }

    IEnumerable<(FormField Field, object? Value)> PendingChanges()
    {
        if (_hasPendingValue) { yield return (this, _pendingValue); }
        foreach (var entry in _pendingCollectionEntries.Values) { yield return entry; }
    }

    void ClearPendingChanges()
    {
        _pendingValue = null;
        _hasPendingValue = false;
        _pendingCollectionEntries.Clear();
    }

    bool HasPendingCollectionEntries() => Options.ValidationPolicy == FormValidationPolicy.StageUntilCommit
        && _pendingCollectionEntries.Count > 0;

    bool CommitCollectionEntries()
    {
        var stagedEntries = _pendingCollectionEntries.Values.ToArray();
        if (!TryApplyStaged(stagedEntries)) { return false; }
        _pendingCollectionEntries.Clear();
        return true;
    }

    static bool TryApplyStaged(IReadOnlyList<(FormField Field, object? Value)> staged)
    {
        if (staged.Count == 0 || staged.Any(static entry => entry.Field.HasInvalidCandidate(entry.Value)))
        {
            return false;
        }

        var originals = staged.Select(static entry => entry.Field._read()).ToArray();
        for (var index = 0; index < staged.Count; index++)
        {
            if (staged[index].Field._write(staged[index].Value))
            {
                continue;
            }

            for (var rollback = index; rollback >= 0; rollback--)
            {
                staged[rollback].Field._write(originals[rollback]);
            }
            return false;
        }

        return true;
    }

    internal void StageCollectionEntry(FormField field, bool dictionary, object? key, object? value) =>
        _pendingCollectionEntries[new CollectionEntryKey(dictionary, key)] = (field, value);

    internal void ClearStagedCollectionEntries() => _pendingCollectionEntries.Clear();

    readonly record struct CollectionEntryKey(bool IsDictionary, object? Key);

    static void InvokeValueChanged(Action<object, object?, object?> callback, object target, FormOptions options,
        string member, object? oldValue, object? newValue)
    {
        try
        {
            callback(target, oldValue, newValue);
        }
        catch (Exception exception)
        {
            options.Report(FormFailureKind.Callback, target, member, exception);
        }
    }

    /// <summary>
    /// Reports that the value behind this field was changed in place, for types edited through their
    /// own properties rather than by assignment — a transform, say.
    /// </summary>
    public void Touch() => _mutationNotifier?.Invoke(Target);

    internal void NotifyCollectionChanged(CollectionChange change) => _collectionChanged?.Invoke(Target, change);

    internal void NotifyCollectionChanging(CollectionChange change) => _collectionChanging?.Invoke(Target, change);

    /// <summary>Whether the value refuses writes, from <c>[ReadOnly]</c>, a missing setter or a read-only form.</summary>
    public bool IsReadOnly => IsLocallyReadOnly() || IsDisabledByCondition() || HasReadOnlySource();

    bool IsLocallyReadOnly() => _forcedReadOnly || _metadata?.IsReadOnly == true || _minimumFailure is not null
        || _maximumFailure is not null || Options.ReadOnly || IsReadOnlyByCondition();

    bool IsDisabledByCondition() => _enabledCondition is not null && !EvaluateCondition(_enabledCondition);

    bool HasReadOnlySource() => _sources?.Any(static source => source.IsReadOnly) == true;

    bool IsReadOnlyByCondition()
    {
        return Options.ReadOnlyCondition is { } condition && EvaluateReadOnlyCondition(condition);
    }

    bool EvaluateReadOnlyCondition(Func<bool> condition)
    {
        try { return condition(); }
        catch (Exception ex)
        {
            Options.Report(FormFailureKind.Condition, Target, Name, ex);
            return true;
        }
    }

    /// <summary>Sets a typed runtime visibility rule evaluated against each owning object.</summary>
    /// <param name="condition">Returns true when this field should be shown for an owner.</param>
    /// <returns>This field, for use while composing a form.</returns>
    public FormField ShowIf(Func<object, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        _visibilityCondition = And(_visibilityCondition, condition);
        return this;
    }

    /// <summary>Sets a strongly typed runtime visibility rule for the field's owning object.</summary>
    /// <typeparam name="T">The owner type.</typeparam>
    /// <param name="condition">Returns true when this field should be shown.</param>
    /// <returns>This field, for use while composing a form.</returns>
    public FormField ShowIf<T>(Func<T, bool> condition) where T : class
    {
        ArgumentNullException.ThrowIfNull(condition);
        return ShowIf(target => target is T owner && condition(owner));
    }

    /// <summary>Sets a typed runtime visibility rule that hides this field when it returns true.</summary>
    /// <param name="condition">Returns true when this field should be hidden for an owner.</param>
    /// <returns>This field, for use while composing a form.</returns>
    public FormField HideIf(Func<object, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        _visibilityCondition = And(_visibilityCondition, target => !condition(target));
        return this;
    }

    /// <summary>Sets a strongly typed runtime visibility rule that hides the field when true.</summary>
    /// <typeparam name="T">The owner type.</typeparam>
    /// <param name="condition">Returns true when this field should be hidden.</param>
    /// <returns>This field, for use while composing a form.</returns>
    public FormField HideIf<T>(Func<T, bool> condition) where T : class
    {
        ArgumentNullException.ThrowIfNull(condition);
        return HideIf(target => target is T owner && condition(owner));
    }

    /// <summary>Sets a strongly typed runtime rule that disables editing when false.</summary>
    /// <typeparam name="T">The owner type.</typeparam>
    /// <param name="condition">Returns true when the field should accept edits.</param>
    /// <returns>This field, for use while composing a form.</returns>
    public FormField EnableIf<T>(Func<T, bool> condition) where T : class
    {
        ArgumentNullException.ThrowIfNull(condition);
        _enabledCondition = And(_enabledCondition, target => target is T owner && condition(owner));
        return this;
    }

    void BindConditions(MemberMetadata metadata, object target, FormOptions options)
    {
        foreach (var attribute in metadata.GetAttributes<ConditionAttribute>())
        {
            if (!ConditionResolver.TryBind(target.GetType(), attribute.MemberName, attribute.HasExpectedValue,
                    attribute.ExpectedValue, out var read, out var failure))
            {
                options.Report(FormFailureKind.Condition, target, metadata.Member.Name, failure!);
                AddInvalidCondition(attribute);
                continue;
            }

            switch (attribute)
            {
                case ShowIfAttribute:
                    _visibilityCondition = And(_visibilityCondition, read);
                    break;
                case HideIfAttribute:
                    _visibilityCondition = And(_visibilityCondition, owner => !read(owner));
                    break;
                case EnableIfAttribute:
                    _enabledCondition = And(_enabledCondition, read);
                    break;
                case DisableIfAttribute:
                    _enabledCondition = And(_enabledCondition, owner => !read(owner));
                    break;
            }
        }

        foreach (var attribute in metadata.GetAttributes<ValidateInputAttribute>())
        {
            var message = attribute.Message ?? $"{Label} is invalid";
            if (!ValidatorResolver.TryBind(target.GetType(), attribute.ValidatorName, ValueType, out var isValid,
                    out var failure))
            {
                options.Report(FormFailureKind.Validation, target, metadata.Member.Name, failure!);
                (_validatorFailures ??= []).Add($"Validation unavailable for {Label}: {failure!.Message}");
                continue;
            }

            (_validators ??= []).Add((isValid, message, attribute.ValidatorName, ValidationSeverity.Information));
        }
    }

    internal void AddValidator(Func<object, object?, bool> validator, string message, string name = "typed rule",
        ValidationSeverity severity = ValidationSeverity.Information) =>
        (_validators ??= []).Add((validator, message, name, severity));

    void AddInvalidCondition(ConditionAttribute attribute) =>
        AddInvalidCondition(attribute is ShowIfAttribute or HideIfAttribute);

    void AddInvalidCondition(bool affectsVisibility)
    {
        if (affectsVisibility)
        {
            _visibilityCondition = And(_visibilityCondition, static _ => false);
            return;
        }
        _enabledCondition = And(_enabledCondition, static _ => false);
    }

    static Func<object, bool> And(Func<object, bool>? first, Func<object, bool> second) =>
        first is null ? second : target => first(target) && second(target);

    /// <summary>Whether this field passes its runtime visibility rules for every represented owner.</summary>
    public bool IsVisible => (_visibilityCondition is null || EvaluateCondition(_visibilityCondition))
        && (_sources is null || _sources.All(static source => source.IsVisible));

    bool EvaluateCondition(Func<object, bool> condition)
    {
        if (_sources is { } sources)
        {
            return sources.All(source => source.EvaluateCondition(condition));
        }

        try
        {
            return condition(Target);
        }
        catch (Exception ex)
        {
            Options.Report(FormFailureKind.Condition, Target, Name, ex);
            return false;
        }
    }

    internal IReadOnlyList<string> ValidationMessages() => Validate()
        .Where(static result => !result.IsRequired)
        .Select(static result => result.Message)
        .Distinct(StringComparer.Ordinal).ToArray();

    /// <summary>Runs the field's validators and returns headless results with member and owner identity.</summary>
    [PublicAPI]
    public IReadOnlyList<FormValidationResult> Validate()
    {
        if (_sources is { } sources)
        {
            return sources.SelectMany(static source => source.Validate()).ToArray();
        }

        if (!HasValidationRules())
        {
            return [];
        }

        var value = GetValue();
        var results = GetResolutionFailures();
        AddRequiredFailure(results, value);
        AddValidatorFailures(results, value);
        return results;
    }

    bool HasValidationRules() => _validators is not null || _validatorFailures is not null || _required is not null;

    List<FormValidationResult> GetResolutionFailures() => _validatorFailures is null ? [] :
        [.. _validatorFailures.Select(message => new FormValidationResult(Target, Name, "validator resolution",
            ValidationSeverity.Error, message))];

    void AddRequiredFailure(List<FormValidationResult> results, object? value)
    {
        if (_required is not null && IsRequiredMissing(value))
        {
            results.Add(new FormValidationResult(Target, Name, "Required", ValidationSeverity.Error,
                _required.Message ?? $"{Label} is required")
            { IsRequired = true });
        }
    }

    void AddValidatorFailures(List<FormValidationResult> results, object? value)
    {
        if (_validators is null)
        {
            return;
        }
        foreach (var (isValid, message, name, severity) in _validators)
        {
            try
            {
                if (!isValid(Target, value))
                {
                    results.Add(new FormValidationResult(Target, Name, name, severity, message));
                }
            }
            catch (Exception ex)
            {
                Options.Report(FormFailureKind.Validation, Target, Name, ex);
                results.Add(new FormValidationResult(Target, Name, name, ValidationSeverity.Error,
                    $"Validation failed for {Label}: {ExceptionMessage(ex)}"));
            }
        }
    }

    static bool IsRequiredMissing(object? value) => value switch
    {
        null => true,
        string text => string.IsNullOrWhiteSpace(text),
        ICollection collection => collection.Count == 0,
        _ => false,
    };

    static string ExceptionMessage(Exception exception) =>
        exception is TargetInvocationException { InnerException: { } inner } ? inner.Message : exception.Message;

    /// <summary>The inclusive bounds from <c>[Range]</c>, or null when the value is unbounded.</summary>
    public (float Min, float Max)? Range =>
        Attribute<RangeAttribute>() is { } range ? (range.Min, range.Max) : null;

    /// <summary>The inclusive minimum from <c>[MinValue]</c>, or null when no minimum is configured.</summary>
    public double? Minimum => _minimum?.Minimum;

    /// <summary>The inclusive maximum from <c>[MaxValue]</c>, or null when no maximum is configured.</summary>
    [PublicAPI]
    public double? Maximum => _maximum?.Maximum;

    /// <summary>Looks up an attribute on the member, for drawers that honour ranges, tooltips and such.</summary>
    /// <typeparam name="TAttribute">The attribute to find.</typeparam>
    public TAttribute? Attribute<TAttribute>() where TAttribute : Attribute =>
        _metadata?.GetAttribute<TAttribute>();

    /// <summary>Turns <c>MaxResolution</c> into <c>Max Resolution</c>.</summary>
    internal static string Humanize(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return name;
        }

        var text = new StringBuilder(name.Length + 8);
        text.Append(char.ToUpperInvariant(name[0]));

        for (var i = 1; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && !char.IsUpper(name[i - 1]))
            {
                text.Append(' ');
            }

            text.Append(name[i]);
        }

        return text.ToString();
    }
}
