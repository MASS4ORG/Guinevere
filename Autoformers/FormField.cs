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
        BindCustomAdd(metadata, target, options);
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
    /// Reports that the value behind this field was changed in place, for types edited through their
    /// own properties rather than by assignment — a transform, say.
    /// </summary>
    public void Touch() => _mutationNotifier?.Invoke(Target);

    internal void NotifyCollectionChanged(CollectionChange change) => _collectionChanged?.Invoke(Target, change);

    internal void NotifyCollectionChanging(CollectionChange change) => _collectionChanging?.Invoke(Target, change);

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
