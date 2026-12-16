namespace Autoformers;

public sealed partial class FormField
{
    IReadOnlyList<Button> _inlineButtons = [];

    /// <summary>Buttons declared on this field with <c>[InlineButton]</c>.</summary>
    internal IReadOnlyList<Button> InlineButtons => _inlineButtons;

    static IReadOnlyList<Button> CombineInlineButtons(IReadOnlyList<FormField> fields)
    {
        var count = fields.Min(static field => field._inlineButtons.Count);
        var buttons = new List<Button>(count);
        for (var index = 0; index < count; index++)
        {
            var actions = fields.Select(field => field._inlineButtons[index]).ToArray();
            if (actions.Any(action => action.Label != actions[0].Label || action.Identity != actions[0].Identity))
            {
                continue;
            }

            buttons.Add(new Button(actions[0].Label, () =>
            {
                foreach (var action in actions)
                {
                    action.Invoke();
                }
            }, () => actions.All(static action => action.IsEnabled))
            {
                Icon = actions[0].Icon,
                IconAlignment = actions[0].IconAlignment,
                ButtonColor = actions[0].ButtonColor,
                TextColor = actions[0].TextColor,
                IconColor = actions[0].IconColor,
                CanShow = () => actions.All(static action => action.IsVisible),
                Owner = actions[0].Owner,
            });
        }

        return buttons;
    }


    void BindInlineButtons(MemberMetadata metadata, object target, FormOptions options)
    {
        var attributes = metadata.GetAttributes<InlineButtonAttribute>();
        if (attributes.Count == 0)
        {
            return;
        }

        var buttons = new List<Button>(attributes.Count);
        foreach (var attribute in attributes)
        {
            var method = FindInlineAction(target.GetType(), attribute.ActionName, metadata.ValueType);
            if (method is null)
            {
                options.Report(FormFailureKind.Action, target, metadata.Member.Name,
                    new MissingMethodException(target.GetType().FullName, attribute.ActionName));
                continue;
            }

            var label = attribute.Label ?? Humanize(attribute.ActionName);
            buttons.Add(new Button(label, () => InvokeInlineButton(method, target, metadata.Member.Name, options),
                () => !IsReadOnly)
            {
                Identity = attribute.ActionName,
                Icon = attribute.Icon,
                IconAlignment = attribute.IconAlignment,
                ButtonColor = attribute.ButtonColor,
                TextColor = attribute.TextColor,
                IconColor = attribute.IconColor,
                CanShow = InlineVisibility(attribute, metadata, target, options),
                Owner = this,
            });
        }

        _inlineButtons = buttons.AsReadOnly();
    }

    /// <summary>
    /// The action an inline button runs: no parameter or one taking the field's value, returning nothing or a value
    /// the field can hold.
    /// </summary>
    static MethodInfo? FindInlineAction(Type owner, string name, Type valueType) =>
        owner.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .FirstOrDefault(method => method.Name == name && !method.ContainsGenericParameters
                && (method.ReturnType == typeof(void) || valueType.IsAssignableFrom(method.ReturnType))
                && method.GetParameters() is var parameters
                && (parameters.Length == 0
                    || parameters.Length == 1 && !parameters[0].ParameterType.IsByRef
                    && parameters[0].ParameterType.IsAssignableFrom(valueType)));

    /// <summary>The live <c>ShowIf</c> rule, resolved like a field condition; a rule that fails hides the button.</summary>
    static Func<bool>? InlineVisibility(InlineButtonAttribute attribute, MemberMetadata metadata, object target,
        FormOptions options)
    {
        if (attribute.ShowIf is not { } name)
        {
            return null;
        }

        if (!ConditionResolver.TryBind(target.GetType(), name.TrimStart('$'), false, null, out var read,
                out var failure))
        {
            options.Report(FormFailureKind.Condition, target, metadata.Member.Name, failure!);
            return static () => false;
        }

        return () =>
        {
            try
            {
                return read(target);
            }
            catch (Exception ex)
            {
                options.Report(FormFailureKind.Condition, target, metadata.Member.Name, ex);
                return false;
            }
        };
    }

    void InvokeInlineButton(MethodInfo method, object target, string member, FormOptions options)
    {
        try
        {
            var arguments = method.GetParameters().Length == 0 ? null : new[] { GetValue() };
            var result = method.Invoke(target, arguments);
            // The write notifies the host itself, so a returned value is announced once.
            if (method.ReturnType == typeof(void) || !SetValue(result))
            {
                options.MutationNotifier?.Invoke(target);
            }
        }
        catch (Exception exception)
        {
            options.Report(FormFailureKind.Action, target, member, exception);
        }
    }
}
