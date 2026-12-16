namespace Autoformers;

/// <summary>Option and inline editing policies for a form field.</summary>
public sealed partial class FormField
{
    Func<IReadOnlyList<FormValueOption>>? _valueOptions;
    ElementDropdown? _elementDropdown;
    ValueDropdownAttribute? _dropdownSettings;
    Func<object, IEnumerable<Type>>? _typeProvider;
    TypeFilterAttribute? _inheritedTypeFilter;

    /// <summary>
    /// A dropdown on a list: each element picks from the provider's element options, and the list's policy decides
    /// how those options see the other elements.
    /// </summary>
    /// <param name="ReadOptions">Reads the provider's options for one element.</param>
    /// <param name="IsUnique">Whether a pick may not duplicate another element.</param>
    /// <param name="ExcludeExisting">Whether options held by other elements are hidden from an element.</param>
    /// <param name="DrawElements">Whether each element draws its own dropdown; false leaves the add control to pick.</param>
    /// <param name="Settings">The attribute whose popup and copy settings each element and the add control follow.</param>
    internal sealed record ElementDropdown(Func<IReadOnlyList<FormValueOption>> ReadOptions, bool IsUnique,
        bool ExcludeExisting, bool DrawElements, ValueDropdownAttribute Settings);

    /// <summary>The element dropdown policy of a list field, or null when the field is not a list with one.</summary>
    internal ElementDropdown? ElementDropdownPolicy => _elementDropdown;

    void BindValueDropdown(MemberMetadata metadata, object target, FormOptions options)
    {
        if (metadata.GetAttribute<ValueDropdownAttribute>() is not { } dropdown)
        {
            return;
        }

        // A list shows its provider's values per element, so the provider is bound for the element type.
        var elementType = ListElementType(ValueType);
        var providerName = dropdown.ProviderName.StartsWith('$') ? dropdown.ProviderName[1..] : dropdown.ProviderName;
        var bound = ValueDropdownResolver.TryBind(target.GetType(), elementType ?? ValueType, providerName,
            out var provider, out var failure);
        if (!bound)
        {
            options.Report(FormFailureKind.Read, target, dropdown.ProviderName, failure!);
        }

        Func<IReadOnlyList<FormValueOption>> read = bound
            ? () => SortedOptions(ReadValueOptions(provider, target, options, Name, elementType ?? ValueType), dropdown)
            : static () => [];
        _dropdownSettings = dropdown;
        if (elementType is null)
        {
            _valueOptions = read;
        }
        else
        {
            _elementDropdown = new ElementDropdown(read, dropdown.IsUniqueList, dropdown.ExcludeExistingValuesInList,
                dropdown.DrawDropdownForListElements, dropdown);
        }
    }

    /// <summary>The options by label, ordinal and ignoring case, when the attribute sorts; the sort is stable.</summary>
    static IReadOnlyList<FormValueOption> SortedOptions(IReadOnlyList<FormValueOption> options,
        ValueDropdownAttribute dropdown) => dropdown.SortDropdownItems
        ? [.. options.OrderBy(static option => option.Label, StringComparer.OrdinalIgnoreCase)]
        : options;

    /// <summary>The attribute settings of this field's value dropdown, or null when it has none.</summary>
    internal ValueDropdownAttribute? DropdownSettings =>
        _dropdownSettings ?? _sources?.Select(static source => source.DropdownSettings).FirstOrDefault(
            static settings => settings is not null);

    /// <summary>The dropdown popup title with any <c>$member</c> reference read from the owner, or null for none.</summary>
    internal string? DropdownTitle(string? title) =>
        string.IsNullOrEmpty(title) ? null : PresentationMember.Text(this, title);

    /// <summary>
    /// Writes a picked option. A reference-type option is copied first when the dropdown copies values, once per owner
    /// so no two owners share an instance; a copy that fails is reported and nothing is written.
    /// </summary>
    internal bool SetPicked(object? value)
    {
        if (DropdownSettings is not { CopyValues: true } || value is null || value is string || value.GetType().IsValueType)
        {
            return SetValue(value);
        }

        if (_sources is { } sources)
        {
            var written = true;
            foreach (var source in sources)
            {
                written &= source.SetPicked(value);
            }

            return written;
        }

        try
        {
            return SetValue(ValueCloner.Clone(value));
        }
        catch (Exception exception)
        {
            Options.Report(FormFailureKind.Write, Target, Name, exception);
            return false;
        }
    }

    /// <summary>The element type of a list, array or <c>IList&lt;T&gt;</c> value type, or null for any other type.</summary>
    internal static Type? ListElementType(Type type)
    {
        if (type == typeof(string))
        {
            return null;
        }

        var list = type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IList<>)
            ? type
            : type.GetInterfaces().FirstOrDefault(static i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IList<>));
        return list?.GetGenericArguments()[0];
    }

    /// <summary>
    /// The options one list element may pick: all provider options, minus those held by other elements when the list
    /// excludes existing values. The element's own value always stays available.
    /// </summary>
    internal IReadOnlyList<FormValueOption> ElementOptions(int index, IList entries, ElementDropdown policy)
    {
        var options = policy.ReadOptions();
        if (!policy.ExcludeExisting)
        {
            return options;
        }

        return [.. options.Where(option => !HeldByOther(entries, index, option.Value))];
    }

    /// <summary>
    /// The options an add-by-dropdown list offers for a new element: those no element holds when the list is unique
    /// or excludes existing values, since such an add would be refused otherwise.
    /// </summary>
    internal IReadOnlyList<FormValueOption> AddOptions(IList entries, ElementDropdown policy)
    {
        var options = policy.ReadOptions();
        if (!policy.IsUnique && !policy.ExcludeExisting)
        {
            return options;
        }

        return [.. options.Where(option => !HeldByOther(entries, -1, option.Value))];
    }

    /// <summary>Whether a value other than the element at <paramref name="index"/> already holds it.</summary>
    internal static bool HeldByOther(IList entries, int index, object? value)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (i != index && Equals(entries[i], value))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gives a list element the options its list allows it to pick.</summary>
    internal void BindElementOptions(Func<IReadOnlyList<FormValueOption>> options, ValueDropdownAttribute settings)
    {
        _valueOptions = options;
        _dropdownSettings = settings;
    }

    /// <summary>Sets live typed options supplied by a strongly typed owner rule.</summary>
    /// <typeparam name="TOwner">The owner type.</typeparam>
    /// <typeparam name="TValue">The field value type.</typeparam>
    /// <param name="provider">Returns the choices available for the current owner state.</param>
    /// <returns>This field, for use while composing a form.</returns>
    [PublicAPI]
    public FormField ValueDropdown<TOwner, TValue>(Func<TOwner, IEnumerable<ValueOption<TValue>>> provider)
        where TOwner : class
    {
        ArgumentNullException.ThrowIfNull(provider);
        if (ValueType != typeof(TValue))
        {
            throw new ArgumentException($"Dropdown option type '{typeof(TValue)}' must match field type '{ValueType}'.",
                nameof(provider));
        }

        _valueOptions = () => ReadTypedOptions(provider);
        return this;
    }

    IReadOnlyList<FormValueOption> ReadTypedOptions<TOwner, TValue>(
        Func<TOwner, IEnumerable<ValueOption<TValue>>> provider) where TOwner : class
    {
        var perOwner = new List<IReadOnlyList<FormValueOption>>();
        foreach (var source in Sources)
        {
            try
            {
                if (source.Target is not TOwner owner)
                {
                    throw new InvalidOperationException($"Dropdown owner must be {typeof(TOwner).Name}.");
                }

                perOwner.Add([.. provider(owner).Select(static option => new FormValueOption(option.Label, option.Value))]);
            }
            catch (Exception ex)
            {
                Options.Report(FormFailureKind.Read, source.Target, Name, ex);
                return [];
            }
        }

        return IntersectOptions(perOwner);
    }

    /// <summary>Whether this field is drawn as one dropdown; a list with a dropdown is drawn as a group instead.</summary>
    internal bool HasValueDropdown => _elementDropdown is null && (_valueOptions is not null
        || _metadata?.GetAttribute<ValueDropdownAttribute>() is not null
        || _sources?.Any(static source => source.HasValueDropdown) == true);

    internal IReadOnlyList<FormValueOption> ValueOptions()
    {
        if (IsReadOnly)
        {
            return [];
        }

        if (_valueOptions is not null)
        {
            return _valueOptions();
        }

        if (_sources is null) { return []; }
        return IntersectOptions(_sources.Select(static source => source.ValueOptions())
            .ToArray());
    }

    static IReadOnlyList<FormValueOption> IntersectOptions(IReadOnlyList<IReadOnlyList<FormValueOption>> perOwner)
    {
        if (perOwner.Count == 0) { return []; }
        var supported = perOwner.Skip(1).Select(options => options.Select(static option => option.Value).ToHashSet())
            .ToArray();
        return [.. perOwner[0].DistinctBy(static option => option.Value)
            .Where(option => supported.All(values => values.Contains(option.Value)))];
    }

    internal bool AllowsInlineType(Type type)
    {
        if (InlineEditorFor(type) is { Enabled: false })
        {
            return false;
        }

        var filter = TypeFilter;
        return filter is null || ReadAllowedTypes(filter).Any(allowed => allowed.IsAssignableFrom(type));
    }

    /// <summary>The inline editor settings of this member, else those declared on the value's type.</summary>
    internal InlineEditorAttribute? InlineEditorFor(Type valueType) =>
        _metadata?.GetAttribute<InlineEditorAttribute>()
        ?? valueType.GetCustomAttribute<InlineEditorAttribute>(true);

    /// <summary>Whether this field has a type filter that can offer runtime type choices.</summary>
    internal bool HasTypeFilter => TypeFilter is { } filter
        && (filter.AllowedTypes.Count > 0 || filter.ProviderName is not null);

    /// <summary>The type filter on this member, or on the list this element belongs to.</summary>
    internal TypeFilterAttribute? TypeFilter => _metadata?.GetAttribute<TypeFilterAttribute>() ?? _inheritedTypeFilter;

    /// <summary>Gives a list element the type filter of its list, so each element offers the type picker.</summary>
    internal void InheritElementTypeFilter(FormField collection)
    {
        _inheritedTypeFilter = collection.TypeFilter;
        _typeProvider = collection._typeProvider;
    }

    /// <summary>Whether a type picker offers a None entry: a writable, non-required field the form options let hold null.</summary>
    internal bool AllowsNullType => !IsReadOnly && Attribute<RequiredAttribute>() is null
        && Options.CanAssignNull(ValueType);

    /// <summary>Runtime types this field may create, limited to constructible types accepted by its declared type.</summary>
    internal IReadOnlyList<Type> SelectableTypes(Func<Type, bool>? canInline)
    {
        if (TypeFilter is not { } filter || IsReadOnly)
        {
            return [];
        }

        if (_sources is { } sources)
        {
            return IntersectTypes(sources.Select(source => source.SelectableTypes(canInline)).ToArray());
        }

        return [.. ReadAllowedTypes(filter).Distinct()
            .Where(type => ValueType.IsAssignableFrom(type) && !type.IsAbstract && !type.IsInterface
                && !type.ContainsGenericParameters && (type.IsValueType || type.GetConstructor(Type.EmptyTypes) is not null)
                && canInline?.Invoke(type) != false)];
    }

    IReadOnlyList<Type> ReadAllowedTypes(TypeFilterAttribute filter)
    {
        if (_sources is { } sources)
        {
            return IntersectTypes([.. sources.Select(source => source.ReadAllowedTypes(filter))]);
        }
        IEnumerable<Type> allowedTypes = filter.AllowedTypes;
        if (_typeProvider is not null)
        {
            try
            {
                allowedTypes = _typeProvider(Target) ?? throw new InvalidOperationException(
                    "Type filter provider returned null.");
            }
            catch (Exception exception)
            {
                Options.Report(FormFailureKind.Read, Target, filter.ProviderName ?? Name, exception);
                return [];
            }
        }

        return [.. allowedTypes];
    }

    static IReadOnlyList<Type> IntersectTypes(IReadOnlyList<IReadOnlyList<Type>> perOwner)
    {
        if (perOwner.Count == 0) { return []; }
        var supported = perOwner.Skip(1).Select(static types => types.ToHashSet()).ToArray();
        return [.. perOwner[0].Distinct().Where(type => supported.All(types => types.Contains(type)))];
    }

    /// <summary>Creates and assigns a new allowed runtime value, or null for a null type, through the normal write path.</summary>
    internal bool SelectType(Type? type)
    {
        if (type is null)
        {
            return AllowsNullType && SetValue(null);
        }

        if (!SelectableTypes(null).Contains(type))
        {
            return false;
        }

        if (_sources is { } sources)
        {
            var success = true;
            foreach (var source in sources)
            {
                success &= source.SelectType(type);
            }
            return success;
        }

        try
        {
            return SetValue(Activator.CreateInstance(type));
        }
        catch (Exception exception)
        {
            Options.Report(FormFailureKind.Write, Target, Name, exception);
            return false;
        }
    }

    static IReadOnlyList<FormValueOption> ReadValueOptions(Func<object, IEnumerable> provider, object owner,
        FormOptions options, string member, Type valueType)
    {
        try
        {
            return [.. provider(owner).Cast<object?>().Select(value => NormalizeOption(value, valueType))];
        }
        catch (Exception ex)
        {
            options.Report(FormFailureKind.Read, owner, member, ex);
            return [];
        }
    }

    static FormValueOption NormalizeOption(object? value, Type valueType)
    {
        var option = value is IFormValueOption labeled
            ? new FormValueOption(labeled.Label, labeled.Value)
            : new FormValueOption(value?.ToString() ?? string.Empty, value);
        if (option.Value is null ? valueType.IsValueType && Nullable.GetUnderlyingType(valueType) is null
            : !valueType.IsInstanceOfType(option.Value))
        {
            throw new InvalidOperationException($"Dropdown value is not compatible with '{valueType}'.");
        }
        return option;
    }
}
