using System.Collections.Concurrent;

namespace Autoformers;

/// <summary>
/// Turns an object into a <see cref="FormModel"/> by reflection. The member list is cached per type,
/// because an inspector rebuilds this many times a second.
/// </summary>
public static class FormBuilder
{
    const BindingFlags MemberScope =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    static readonly ConditionalWeakTable<Type, Lazy<IReadOnlyList<MemberMetadata>>> MembersByType = new();
    static readonly ConditionalWeakTable<Type, Lazy<IReadOnlyList<MemberInfo>>> MemberViewsByType = new();
    static readonly ConditionalWeakTable<Type, Lazy<MethodInfo[]>> ButtonMethodsByType = new();
    static readonly ConditionalWeakTable<object, ConcurrentDictionary<MethodInfo, ActionState>> ActionStates = new();

    /// <summary>Builds the form for a plain object: one section holding its editable members.</summary>
    /// <param name="target">The object to inspect.</param>
    /// <param name="options">The consumer's policy; <see cref="FormOptions.Default"/> when null.</param>
    public static FormModel Build(object target, FormOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(target);

        var title = target is ITitled titled ? titled.Title : target.GetType().Name;
        return new FormModel(target, [Section(target, title, options)]);
    }

    /// <summary>Builds a form and applies typed rules to each field before the model is returned.</summary>
    public static FormModel Build<T>(T target, IFormRules<T> rules, FormOptions? options = null) where T : class
    {
        ArgumentNullException.ThrowIfNull(rules);
        var builder = new FormRuleBuilder<T>();
        rules.Configure(builder);
        var model = Build(target, options);
        foreach (var field in model.Sections.SelectMany(static section => section.Fields))
        {
            builder.Apply(field);
        }

        return model;
    }

    /// <summary>Builds a form with rules supplied as a typed configuration callback.</summary>
    public static FormModel Build<T>(T target, Action<FormRuleBuilder<T>> configure, FormOptions? options = null)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new FormRuleBuilder<T>();
        configure(builder);
        var model = Build(target, options);
        foreach (var field in model.Sections.SelectMany(static section => section.Fields))
        {
            builder.Apply(field);
        }

        return model;
    }

    /// <summary>
    /// Builds one section over an object's editable members and <c>[Button]</c> methods, for consumers
    /// composing several objects into one form.
    /// </summary>
    /// <param name="target">The object to inspect.</param>
    /// <param name="title">The section heading.</param>
    /// <param name="options">The consumer's policy; <see cref="FormOptions.Default"/> when null.</param>
    /// <param name="removable">Whether the shell may offer to remove the target.</param>
    public static FormSection Section(object target, string title, FormOptions? options = null, bool removable = false)
    {
        ArgumentNullException.ThrowIfNull(target);
        options ??= FormOptions.Default;

        var fields = EditableMetadata(target.GetType())
            .Where(metadata => CanReadSafely(metadata, target))
            .Select(metadata => FormField.ForMember(metadata.Member, target, options))
            .ToList();

        var buttons = options.ReadOnly ? [] : ButtonsFor(target, options);
        return new FormSection(title, target, fields, removable) { Buttons = buttons };
    }

    /// <summary>The editable members of a type, in inspector order.</summary>
    /// <param name="type">The type to reflect over.</param>
    public static IReadOnlyList<MemberInfo> EditableMembers(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return MemberViewsByType.GetValue(type, static t =>
            new Lazy<IReadOnlyList<MemberInfo>>(() =>
                Array.AsReadOnly([.. EditableMetadata(t).Select(metadata => metadata.Member)]))).Value;
    }

    /// <summary>Cached, ordered metadata for the visible members of a type.</summary>
    public static IReadOnlyList<MemberMetadata> EditableMetadata(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return MembersByType.GetValue(type, static t =>
            new Lazy<IReadOnlyList<MemberMetadata>>(() =>
                Array.AsReadOnly([
                    .. t.GetMembers(MemberScope)
                        .Where(member => member is FieldInfo { FieldType.IsByRefLike: false } || member is PropertyInfo
                            {
                                GetMethod: not null
                            } property
                            && property.GetIndexParameters().Length == 0
                            && !property.PropertyType.IsByRefLike)
                        .Select(MemberMetadata.For)
                        .Where(metadata => metadata.IsVisible)
                        .OrderBy(metadata => metadata.Priority)
                ]))).Value;
    }

    static List<Button> ButtonsFor(object target, FormOptions options)
    {
        var methods = ButtonMethodsByType.GetValue(target.GetType(), static t =>
            new Lazy<MethodInfo[]>(() => [.. t
                .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .Where(method => method.GetCustomAttribute<ButtonAttribute>() is not null
                    || method.GetCustomAttribute<ButtonGroupAttribute>() is not null)
                .Where(method => method.GetParameters().All(parameter => !parameter.ParameterType.IsByRef
                    && !parameter.ParameterType.IsByRefLike))])).Value;
        return [.. methods.Select(method => CreateButton(target, options, method))];
    }

    static Button CreateButton(object target, FormOptions options, MethodInfo method)
    {
        var attribute = method.GetCustomAttribute<ButtonAttribute>() ?? new ButtonAttribute();
        var parameters = method.GetParameters();
        var state = ActionStates.GetValue(target, static _ => new ConcurrentDictionary<MethodInfo, ActionState>())
            .GetOrAdd(method, _ => new ActionState([.. parameters.Select(parameter => parameter.HasDefaultValue
                ? parameter.DefaultValue
                : parameter.ParameterType.IsValueType ? Activator.CreateInstance(parameter.ParameterType) : null)]));
        var values = state.Values;
        var arguments = parameters.Select((parameter, index) => new FormField(
            FormField.Humanize(parameter.Name ?? $"Argument {index + 1}"), parameter.ParameterType, target,
            () => values[index], value =>
            {
                if (value is null && parameter.ParameterType.IsValueType
                    && Nullable.GetUnderlyingType(parameter.ParameterType) is null)
                {
                    return false;
                }
                if (value is not null && !parameter.ParameterType.IsInstanceOfType(value))
                {
                    return false;
                }
                values[index] = value;
                return true;
            }, null, isReadOnly: false)
        { Options = options }).ToArray();
        return new Button(attribute.Label is null ? FormField.Humanize(method.Name) : attribute.Label,
                () =>
                {
                    try
                    {
                        if (options.ReadOnlyCondition?.Invoke() == true)
                        {
                            return;
                        }
                    }
                    catch (Exception ex)
                    {
                        options.Report(FormFailureKind.Condition, target, method.Name, ex);
                        return;
                    }

                    try
                    {
                        method.Invoke(target, values);
                        options.MutationNotifier?.Invoke(target);
                    }
                    catch (TargetInvocationException ex) when (ex.InnerException is not null)
                    {
                        options.Report(FormFailureKind.Action, target, method.Name, ex);
                    }
                })
        {
            Arguments = arguments,
            Icon = attribute.Icon,
            Size = attribute.Size,
            GroupName = method.GetCustomAttribute<ButtonGroupAttribute>()?.Name,
            GroupAttributes = [.. method.GetCustomAttributes<Attribute>()
                .Where(attribute => FormLayout.IsGroup(attribute))],
            Identity = method.Name
        };
    }

    sealed record ActionState(object?[] Values);

    /// <summary>A property getter can throw on a half-built object; such members are skipped.</summary>
    static bool CanReadSafely(MemberMetadata metadata, object target)
    {
        if (metadata.Member is not PropertyInfo)
        {
            return true;
        }

        try
        {
            _ = metadata.GetValue(target);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
