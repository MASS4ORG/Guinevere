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
    readonly Func<object?> _read;
    readonly Func<object?, bool> _write;
    readonly Action<object>? _mutationNotifier;
    readonly Action? _valueChanged;
    readonly bool _forcedReadOnly;
    Func<object, bool>? _visibilityCondition;
    Func<object, bool>? _enabledCondition;
    List<(Func<object, object?, bool> IsValid, string Message)>? _validators;
    List<string>? _validatorFailures;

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
        _minimum = metadata.GetAttribute<MinValueAttribute>();
        _minimumFailure = _minimum is null ? null : NumericMinimum.Incompatibility(ValueType, _minimum,
            metadata.GetAttribute<RangeAttribute>() is { } range ? (range.Min, range.Max) : null);
        if (_minimumFailure is { } minimumFailure)
        {
            options.Report(FormFailureKind.Validation, target, Name, minimumFailure);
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
        if (metadata.GetAttribute<OnValueChangedAttribute>() is { } callbackAttribute)
        {
            if (CallbackResolver.TryBind(target.GetType(), callbackAttribute.MethodName, out var callback,
                    out var failure))
            {
                _valueChanged = () => InvokeValueChanged(callback, target, options, Name);
            }
            else
            {
                options.Report(FormFailureKind.Callback, target, Name, failure!);
            }
        }

        _write = value => MemberWriter.TrySet(metadata, target, value, options, _valueChanged);

        BindConditions(metadata, target, options);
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

    /// <summary>The policy this field was built under; entries of a collection inherit their owner's.</summary>
    public FormOptions Options { get; internal init; } = FormOptions.Default;

    /// <summary>The display label from metadata or the field name.</summary>
    public string Label { get; }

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
    public object? GetValue() => _read();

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
        if (IsReadOnly || _minimumFailure is not null)
        {
            return false;
        }

        if (_minimum is null || value is null)
        {
            return _write(value);
        }

        var valueType = Nullable.GetUnderlyingType(ValueType) ?? ValueType;
        if (value.GetType() != valueType)
        {
            try
            {
                value = Convert.ChangeType(value, valueType, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return _write(value);
            }
        }

        try
        {
            return _write(NumericMinimum.Clamp(value, ValueType, _minimum, Range));
        }
        catch (Exception ex)
        {
            Options.Report(FormFailureKind.Validation, Target, Name, ex);
            return false;
        }
    }

    static void InvokeValueChanged(Action<object> callback, object target, FormOptions options, string member)
    {
        try
        {
            callback(target);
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

    /// <summary>Whether the value refuses writes, from <c>[ReadOnly]</c>, a missing setter or a read-only form.</summary>
    public bool IsReadOnly => _forcedReadOnly || _metadata?.IsReadOnly == true || _minimumFailure is not null
        || Options.ReadOnly || IsReadOnlyByCondition()
        || _enabledCondition is not null && !EvaluateCondition(_enabledCondition)
        || _sources?.Any(static source => source.IsReadOnly) == true;

    bool IsReadOnlyByCondition()
    {
        if (Options.ReadOnlyCondition is null)
        {
            return false;
        }

        try
        {
            return Options.ReadOnlyCondition();
        }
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
            if (!ConditionResolver.TryBind(target.GetType(), attribute.MemberName, out var read, out var failure))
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

            (_validators ??= []).Add((isValid, message));
        }
    }

    void AddInvalidCondition(ConditionAttribute attribute)
    {
        if (attribute is ShowIfAttribute or HideIfAttribute)
        {
            _visibilityCondition = And(_visibilityCondition, static _ => false);
        }
        else
        {
            _enabledCondition = And(_enabledCondition, static _ => false);
        }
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

    internal IReadOnlyList<string> ValidationMessages()
    {
        if (_sources is { } sources)
        {
            return sources.SelectMany(static source => source.ValidationMessages()).Distinct(StringComparer.Ordinal).ToArray();
        }

        if (_validators is null && _validatorFailures is null)
        {
            return [];
        }

        List<string> messages = _validatorFailures is null ? [] : [.. _validatorFailures];
        if (_validators is not null)
        {
            foreach (var (isValid, message) in _validators)
            {
                try
                {
                    if (!isValid(Target, GetValue()))
                    {
                        messages.Add(message);
                    }
                }
                catch (Exception ex)
                {
                    Options.Report(FormFailureKind.Validation, Target, Name, ex);
                    messages.Add($"Validation failed for {Label}: {ExceptionMessage(ex)}");
                }
            }
        }

        return messages.Distinct(StringComparer.Ordinal).ToArray();
    }

    static string ExceptionMessage(Exception exception) =>
        exception is TargetInvocationException { InnerException: { } inner } ? inner.Message : exception.Message;

    /// <summary>The inclusive bounds from <c>[Range]</c>, or null when the value is unbounded.</summary>
    public (float Min, float Max)? Range =>
        Attribute<RangeAttribute>() is { } range ? (range.Min, range.Max) : null;

    /// <summary>The inclusive minimum from <c>[MinValue]</c>, or null when no minimum is configured.</summary>
    public double? Minimum => _minimum?.Minimum;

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
