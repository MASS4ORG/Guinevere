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
        var tint = method.GetCustomAttribute<GuiColorAttribute>();
        var tintOwner = tint is null ? null : new FormField(FormField.Humanize(method.Name), typeof(object), target,
            () => null, _ => false, null, isReadOnly: true) { Options = options };
        var parameters = method.GetParameters();
        var values = ActionValues(target, method, parameters);
        var arguments = parameters
            .Select((parameter, index) => ArgumentField(target, options, parameter, index, values)).ToArray();
        var visibility = ButtonConditions.Visibility(target, method, options);
        var enablement = ButtonConditions.Enablement(target, method, options);
        bool CanRun() => !IsLocked(options, target, method.Name) && (enablement?.Invoke() ?? true);
        return new Button(attribute.Label is null ? FormField.Humanize(method.Name) : attribute.Label,
                () => RunAction(target, options, method, values, CanRun),
                CanRun)
        {
            CanShow = visibility,
            Arguments = arguments,
            Icon = attribute.Icon,
            Size = attribute.Size,
            Tint = tint,
            TintOwner = tintOwner,
            GroupName = method.GetCustomAttribute<ButtonGroupAttribute>()?.Name,
            GroupAttributes = [.. method.GetCustomAttributes<Attribute>()
                .Where(attribute => FormLayout.IsGroup(attribute))],
            Identity = method.Name
        };
    }

    /// <summary>The argument values a method keeps for its target, seeded with each parameter's default.</summary>
    static object?[] ActionValues(object target, MethodInfo method, ParameterInfo[] parameters) =>
        ActionStates.GetValue(target, static _ => new ConcurrentDictionary<MethodInfo, ActionState>())
            .GetOrAdd(method, _ => new ActionState([.. parameters.Select(DefaultArgument)])).Values;

    static object? DefaultArgument(ParameterInfo parameter) => parameter.HasDefaultValue
        ? parameter.DefaultValue
        : parameter.ParameterType.IsValueType ? Activator.CreateInstance(parameter.ParameterType) : null;

    static FormField ArgumentField(object target, FormOptions options, ParameterInfo parameter, int index,
        object?[] values) => new(FormField.Humanize(parameter.Name ?? $"Argument {index + 1}"), parameter.ParameterType,
            target, () => values[index], value => SetArgument(parameter, values, index, value), null, isReadOnly: false)
        { Options = options };

    /// <summary>Stores an argument only when it fits the parameter: no null for a non-nullable value type.</summary>
    static bool SetArgument(ParameterInfo parameter, object?[] values, int index, object? value)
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
    }

    /// <summary>Runs a button's method when its live rules allow it; an exception from the method is reported.</summary>
    static void RunAction(object target, FormOptions options, MethodInfo method, object?[] values, Func<bool> canRun)
    {
        if (!canRun())
        {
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
    }

    sealed record ActionState(object?[] Values);

    /// <summary>Evaluates the live read-only rule now; a throwing rule is reported and locks the action.</summary>
    static bool IsLocked(FormOptions options, object target, string member)
    {
        if (options.ReadOnlyCondition is not { } condition)
        {
            return false;
        }

        try
        {
            return condition();
        }
        catch (Exception ex)
        {
            options.Report(FormFailureKind.Condition, target, member, ex);
            return true;
        }
    }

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
