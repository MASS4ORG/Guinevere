namespace Autoformers;

/// <summary>
/// Binds the <c>[ShowIf]</c>, <c>[HideIf]</c>, <c>[EnableIf]</c> and <c>[DisableIf]</c> rules on a <c>[Button]</c>
/// method to its target. A rule that cannot bind or throws fails the way a field rule does: it hides a show or hide
/// rule and disables an enable or disable rule.
/// </summary>
static class ButtonConditions
{
    /// <summary>The live visibility of an action, or null when no show or hide rule applies.</summary>
    internal static Func<bool>? Visibility(object target, MethodInfo method, FormOptions options) =>
        Conjunction(target, method, options, static attribute => attribute is ShowIfAttribute or HideIfAttribute);

    /// <summary>The live enabled state of an action apart from its read-only rule, or null when none applies.</summary>
    internal static Func<bool>? Enablement(object target, MethodInfo method, FormOptions options) =>
        Conjunction(target, method, options, static attribute => attribute is EnableIfAttribute or DisableIfAttribute);

    static Func<bool>? Conjunction(object target, MethodInfo method, FormOptions options,
        Func<ConditionAttribute, bool> selects)
    {
        Func<bool>? combined = null;
        foreach (var attribute in method.GetCustomAttributes<ConditionAttribute>().Where(selects))
        {
            var rule = Rule(target, method, options, attribute);
            var previous = combined;
            combined = previous is null ? rule : () => previous() && rule();
        }

        return combined;
    }

    static Func<bool> Rule(object target, MethodInfo method, FormOptions options, ConditionAttribute attribute)
    {
        if (!ConditionResolver.TryBind(target.GetType(), attribute.MemberName, attribute.HasExpectedValue,
                attribute.ExpectedValue, out var read, out var failure))
        {
            options.Report(FormFailureKind.Condition, target, method.Name, failure!);
            return static () => false;
        }

        // A hide or disable rule holds while its member does not match.
        var inverted = attribute is HideIfAttribute or DisableIfAttribute;
        return () =>
        {
            try
            {
                return read(target) != inverted;
            }
            catch (Exception ex)
            {
                options.Report(FormFailureKind.Condition, target, method.Name, ex);
                return false;
            }
        };
    }
}
