using System.Collections.Concurrent;

namespace Autoformers;

public static partial class FormBuilder
{
    const BindingFlags MethodScope = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
        | BindingFlags.Static | BindingFlags.FlattenHierarchy;

    static readonly ConditionalWeakTable<Type, Lazy<MethodInfo[]>> ButtonMethodsByType = new();
    static readonly ConditionalWeakTable<object, ConcurrentDictionary<MethodInfo, ActionState>> ActionStates = new();

    static List<Button> ButtonsFor(object target, FormOptions options)
    {
        var methods = ButtonMethodsByType.GetValue(target.GetType(), static t =>
            new Lazy<MethodInfo[]>(() => [.. t
                .GetMethods(MethodScope)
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
        var decorators = method.GetCustomAttributes<Attribute>()
            .Where(static decorator => decorator is TitleAttribute or InfoBoxAttribute or PropertySpaceAttribute)
            .ToArray();
        var owner = new FormField(FormField.Humanize(method.Name), typeof(object), target, () => null, _ => false, null,
            isReadOnly: true)
        { Options = options };
        var tintOwner = tint is null && decorators.Length == 0 ? null : owner;
        var parameters = method.GetParameters();
        var state = ActionStateFor(target, method, parameters);
        var values = state.Values;
        var arguments = parameters
            .Select((parameter, index) => ArgumentField(target, options, parameter, index, values)).ToArray();
        var visibility = ButtonConditions.Visibility(target, method, options);
        var enablement = ButtonConditions.Enablement(target, method, options);
        bool CanRun() => !IsLocked(options, target, method.Name) && (enablement?.Invoke() ?? true);
        var showsResult = attribute.DrawResult && ReturnsValue(method);
        return new Button(attribute.Label is null ? FormField.Humanize(method.Name) : attribute.Label,
                () => RunAction(target, options, method, state, CanRun),
                CanRun)
        {
            CanShow = visibility,
            Arguments = arguments,
            Icon = attribute.Icon,
            Size = attribute.Size,
            Height = attribute.ButtonHeight,
            Stretch = attribute.HasDefinedStretch ? attribute.Stretch : null,
            ButtonAlignment = attribute.HasDefinedButtonAlignment ? attribute.ButtonAlignment : null,
            IconAlignment = attribute.HasDefinedButtonIconAlignment ? attribute.IconAlignment : null,
            Style = attribute.Style,
            Expanded = attribute.Expanded,
            DisplayParameters = attribute.DisplayParameters,
            Priority = method.GetCustomAttribute<SetOrderAttribute>()?.Priority ?? 0,
            Result = showsResult ? state.Result : null,
            ResultType = showsResult ? method.ReturnType : null,
            Tint = tint,
            TintOwner = tintOwner,
            Decorators = decorators,
            DecoratorOwner = tintOwner,
            Owner = owner,
            GroupName = method.GetCustomAttribute<ButtonGroupAttribute>()?.Name,
            GroupAttributes = [.. method.GetCustomAttributes<Attribute>()
                .Where(attribute => FormLayout.IsGroup(attribute))],
            Identity = method.Name
        };
    }

    /// <summary>Whether a method returns a value worth showing; tasks and pointers are not drawn.</summary>
    static bool ReturnsValue(MethodInfo method)
    {
        var type = method.ReturnType;
        return type != typeof(void) && !type.IsPointer && !type.IsByRefLike && type != typeof(Task)
            && type != typeof(ValueTask) && !(type.IsGenericType && (type.GetGenericTypeDefinition() == typeof(Task<>)
                || type.GetGenericTypeDefinition() == typeof(ValueTask<>)));
    }

    /// <summary>The argument values and last result a method keeps for its target, seeded with each default.</summary>
    static ActionState ActionStateFor(object target, MethodInfo method, ParameterInfo[] parameters) =>
        ActionStates.GetValue(target, static _ => new ConcurrentDictionary<MethodInfo, ActionState>())
            .GetOrAdd(method, _ => new ActionState([.. parameters.Select(DefaultArgument)]));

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

    /// <summary>
    /// Runs a button's method when its live rules allow it and keeps what it returns; an exception from the method
    /// is reported.
    /// </summary>
    static void RunAction(object target, FormOptions options, MethodInfo method, ActionState state,
        Func<bool> canRun)
    {
        if (!canRun())
        {
            return;
        }

        try
        {
            var returned = method.Invoke(method.IsStatic ? null : target, state.Values);
            if (method.ReturnType != typeof(void))
            {
                state.Result.Value = returned;
                state.Result.Has = true;
            }

            options.MutationNotifier?.Invoke(target);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            options.Report(FormFailureKind.Action, target, method.Name, ex);
        }
    }

    sealed record ActionState(object?[] Values)
    {
        internal ButtonResult Result { get; } = new();
    }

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
}
