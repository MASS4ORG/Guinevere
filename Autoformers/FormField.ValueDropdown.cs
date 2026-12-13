namespace Autoformers;

/// <summary>Option and inline editing policies for a form field.</summary>
public sealed partial class FormField
{
    Func<IReadOnlyList<FormValueOption>>? _valueOptions;

    void BindValueDropdown(MemberMetadata metadata, object target, FormOptions options)
    {
        if (metadata.GetAttribute<ValueDropdownAttribute>() is not { } dropdown)
        {
            return;
        }

        if (ValueDropdownResolver.TryBind(target.GetType(), ValueType, dropdown.ProviderName,
                out var provider, out var failure))
        {
            _valueOptions = () => ReadValueOptions(provider, target, options, Name);
        }
        else
        {
            options.Report(FormFailureKind.Read, target, dropdown.ProviderName, failure!);
            _valueOptions = static () => [];
        }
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

    internal bool HasValueDropdown => _valueOptions is not null
        || _metadata?.GetAttribute<ValueDropdownAttribute>() is not null;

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
        if (_metadata?.GetAttribute<InlineEditorAttribute>() is { Enabled: false })
        {
            return false;
        }

        var filter = _metadata?.GetAttribute<TypeFilterAttribute>();
        return filter is null || filter.AllowedTypes.Any(allowed => allowed.IsAssignableFrom(type));
    }

    static IReadOnlyList<FormValueOption> ReadValueOptions(Func<object, IEnumerable> provider, object owner,
        FormOptions options, string member)
    {
        try
        {
            return [.. provider(owner).Cast<object>().Select(static value => value is IFormValueOption option
                ? new FormValueOption(option.Label, option.Value)
                : throw new InvalidOperationException("Dropdown provider returned an invalid option."))];
        }
        catch (Exception ex)
        {
            options.Report(FormFailureKind.Read, owner, member, ex);
            return [];
        }
    }
}
