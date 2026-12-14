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
            { Icon = actions[0].Icon });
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
            var method = target.GetType().GetMethod(attribute.ActionName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            if (method is null || method.ReturnType != typeof(void))
            {
                options.Report(FormFailureKind.Action, target, metadata.Member.Name,
                    new MissingMethodException(target.GetType().FullName, attribute.ActionName));
                continue;
            }

            var label = attribute.Label ?? Humanize(attribute.ActionName);
            buttons.Add(new Button(label, () => InvokeInlineButton(method, target, metadata.Member.Name, options),
                () => !IsReadOnly)
            { Identity = attribute.ActionName, Icon = attribute.Icon });
        }

        _inlineButtons = buttons.AsReadOnly();
    }

    static void InvokeInlineButton(MethodInfo method, object target, string member, FormOptions options)
    {
        try
        {
            method.Invoke(target, null);
            options.MutationNotifier?.Invoke(target);
        }
        catch (Exception exception)
        {
            options.Report(FormFailureKind.Action, target, member, exception);
        }
    }
}
