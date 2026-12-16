namespace Autoformers;

/// <summary>Defines typed form rules without attributes or reflection by rule authors.</summary>
[PublicAPI]
public interface IFormRules<T> where T : class
{
    /// <summary>Adds conditions and validators to the supplied builder.</summary>
    void Configure(FormRuleBuilder<T> rules);
}

/// <summary>Builds member rules from strongly typed member selectors.</summary>
[PublicAPI]
public sealed class FormRuleBuilder<T> where T : class
{
    readonly Dictionary<string, List<Action<FormField>>> _rules = new(StringComparer.Ordinal);

    /// <summary>Selects a field for conditions and validation.</summary>
    public FormMemberRuleBuilder<T, TValue> For<TValue>(Expression<Func<T, TValue>> member)
    {
        ArgumentNullException.ThrowIfNull(member);
        var body = member.Body is UnaryExpression { NodeType: ExpressionType.Convert } conversion
            ? conversion.Operand : member.Body;
        if (body is not MemberExpression { Member: PropertyInfo or FieldInfo } access
            || access.Expression != member.Parameters[0])
        {
            throw new ArgumentException("A rule selector must directly name a field or property.", nameof(member));
        }

        return new FormMemberRuleBuilder<T, TValue>(this, access.Member.Name);
    }

    internal void Add(string member, Action<FormField> rule)
    {
        if (!_rules.TryGetValue(member, out var rules))
        {
            _rules.Add(member, rules = []);
        }

        rules.Add(rule);
    }

    internal void Apply(FormField field)
    {
        if (_rules.TryGetValue(field.Name, out var rules))
        {
            foreach (var rule in rules)
            {
                rule(field);
            }
        }
    }
}

/// <summary>Adds typed conditions and validation to one selected member.</summary>
[PublicAPI]
public sealed class FormMemberRuleBuilder<T, TValue> where T : class
{
    readonly FormRuleBuilder<T> _parent;
    readonly string _member;

    internal FormMemberRuleBuilder(FormRuleBuilder<T> parent, string member) { _parent = parent; _member = member; }

    /// <summary>Shows the field when the owner condition returns true.</summary>
    public FormMemberRuleBuilder<T, TValue> ShowIf(Func<T, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        _parent.Add(_member, field => field.ShowIf(condition));
        return this;
    }

    /// <summary>Hides the field when the owner condition returns true.</summary>
    public FormMemberRuleBuilder<T, TValue> HideIf(Func<T, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        AddCondition(field => field.HideIf(condition));
        return this;
    }

    /// <summary>Disables editing when the owner condition returns false.</summary>
    public FormMemberRuleBuilder<T, TValue> EnableIf(Func<T, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        AddCondition(field => field.EnableIf(condition));
        return this;
    }

    /// <summary>Disables editing when the owner condition returns true.</summary>
    public FormMemberRuleBuilder<T, TValue> DisableIf(Func<T, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        AddCondition(field => field.EnableIf<T>(owner => !condition(owner)));
        return this;
    }

    void AddCondition(Action<FormField> condition) => _parent.Add(_member, condition);

    /// <summary>Supplies live typed choices from every owner represented by the selected field.</summary>
    public FormMemberRuleBuilder<T, TValue> ValueDropdown(
        Func<T, IEnumerable<ValueOption<TValue>>> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        _parent.Add(_member, field => field.ValueDropdown(provider));
        return this;
    }

    /// <summary>Adds a value validator; false produces an informational validation result.</summary>
    public FormMemberRuleBuilder<T, TValue> Validate(Func<T, TValue, bool> validator, string message)
        => Validate(validator, message, ValidationSeverity.Information);

    /// <summary>Adds a value validator with an explicit result severity.</summary>
    public FormMemberRuleBuilder<T, TValue> Validate(Func<T, TValue, bool> validator, string message,
        ValidationSeverity severity)
    {
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        _parent.Add(_member, field => field.AddValidator((owner, value) =>
            owner is T typed && (value is TValue typedValue ? validator(typed, typedValue) : value is null
                && default(TValue) is null && validator(typed, default!)), message, "typed rule", severity));
        return this;
    }
}
