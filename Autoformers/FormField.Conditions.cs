namespace Autoformers;

/// <summary>Evaluates a field's runtime visibility, enabled and read-only rules for each owning object.</summary>
public sealed partial class FormField
{
    /// <summary>Whether the value refuses writes, from <c>[ReadOnly]</c>, a missing setter or a read-only form.</summary>
    public bool IsReadOnly => IsLocallyReadOnly() || IsDisabledByCondition() || HasReadOnlySource();

    bool IsLocallyReadOnly() => _forcedReadOnly || _metadata?.IsReadOnly == true || _minimumFailure is not null
        || _maximumFailure is not null || Options.ReadOnly || IsReadOnlyByCondition();

    bool IsDisabledByCondition() => _enabledCondition is not null && !EvaluateCondition(_enabledCondition);

    bool HasReadOnlySource() => _sources?.Any(static source => source.IsReadOnly) == true;

    bool IsReadOnlyByCondition()
    {
        return Options.ReadOnlyCondition is { } condition && EvaluateReadOnlyCondition(condition);
    }

    bool EvaluateReadOnlyCondition(Func<bool> condition)
    {
        try { return condition(); }
        catch (Exception ex)
        {
            Options.Report(FormFailureKind.Condition, Target, Name, ex);
            return true;
        }
    }

    /// <summary>Sets a typed runtime visibility rule evaluated against each owning object.</summary>
    /// <param name="condition">Returns true when this field should be shown for an owner.</param>
    /// <returns>This field, for use while composing a form.</returns>
    public FormField ShowIf(Func<object, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        _visibilityCondition = And(_visibilityCondition, condition);
        return this;
    }

    /// <summary>Sets a strongly typed runtime visibility rule for the field's owning object.</summary>
    /// <typeparam name="T">The owner type.</typeparam>
    /// <param name="condition">Returns true when this field should be shown.</param>
    /// <returns>This field, for use while composing a form.</returns>
    public FormField ShowIf<T>(Func<T, bool> condition) where T : class
    {
        ArgumentNullException.ThrowIfNull(condition);
        return ShowIf(target => target is T owner && condition(owner));
    }

    /// <summary>Sets a typed runtime visibility rule that hides this field when it returns true.</summary>
    /// <param name="condition">Returns true when this field should be hidden for an owner.</param>
    /// <returns>This field, for use while composing a form.</returns>
    public FormField HideIf(Func<object, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        _visibilityCondition = And(_visibilityCondition, target => !condition(target));
        return this;
    }

    /// <summary>Sets a strongly typed runtime visibility rule that hides the field when true.</summary>
    /// <typeparam name="T">The owner type.</typeparam>
    /// <param name="condition">Returns true when this field should be hidden.</param>
    /// <returns>This field, for use while composing a form.</returns>
    public FormField HideIf<T>(Func<T, bool> condition) where T : class
    {
        ArgumentNullException.ThrowIfNull(condition);
        return HideIf(target => target is T owner && condition(owner));
    }

    /// <summary>Sets a strongly typed runtime rule that disables editing when false.</summary>
    /// <typeparam name="T">The owner type.</typeparam>
    /// <param name="condition">Returns true when the field should accept edits.</param>
    /// <returns>This field, for use while composing a form.</returns>
    public FormField EnableIf<T>(Func<T, bool> condition) where T : class
    {
        ArgumentNullException.ThrowIfNull(condition);
        _enabledCondition = And(_enabledCondition, target => target is T owner && condition(owner));
        return this;
    }

    void BindConditions(MemberMetadata metadata, object target, FormOptions options)
    {
        foreach (var attribute in metadata.GetAttributes<ConditionAttribute>())
        {
            if (!ConditionResolver.TryBind(target.GetType(), attribute.MemberName, attribute.HasExpectedValue,
                    attribute.ExpectedValue, out var read, out var failure))
            {
                options.Report(FormFailureKind.Condition, target, metadata.Member.Name, failure!);
                AddInvalidCondition(attribute);
                continue;
            }

            ApplyCondition(attribute, read);
        }

        BindValidators(metadata, target, options);
    }

    void ApplyCondition(ConditionAttribute attribute, Func<object, bool> read)
    {
        switch (attribute)
        {
            case ShowIfAttribute:
                _visibilityCondition = And(_visibilityCondition, read);
                break;
            case HideIfAttribute:
                _visibilityCondition = And(_visibilityCondition, owner => !read(owner));
                break;
            case EnableIfAttribute:
                _enabledCondition = And(_enabledCondition, read);
                break;
            case DisableIfAttribute:
                _enabledCondition = And(_enabledCondition, owner => !read(owner));
                break;
        }
    }

    void BindValidators(MemberMetadata metadata, object target, FormOptions options)
    {
        foreach (var attribute in metadata.GetAttributes<ValidateInputAttribute>())
        {
            var message = attribute.DefaultMessage ?? $"{Label} is invalid";
            if (!ValidatorResolver.TryBind(target.GetType(), attribute.Condition, ValueType, out var check,
                    out var failure))
            {
                options.Report(FormFailureKind.Validation, target, metadata.Member.Name, failure!);
                (_validatorFailures ??= []).Add($"Validation unavailable for {Label}: {failure!.Message}");
                continue;
            }

            AddValidator(new FieldValidator(check, message, attribute.Condition, SeverityOf(attribute.MessageType),
                ResolvesMember: true));
        }
    }

    void AddInvalidCondition(ConditionAttribute attribute) =>
        AddInvalidCondition(attribute is ShowIfAttribute or HideIfAttribute);

    void AddInvalidCondition(bool affectsVisibility)
    {
        if (affectsVisibility)
        {
            _visibilityCondition = And(_visibilityCondition, static _ => false);
            return;
        }
        _enabledCondition = And(_enabledCondition, static _ => false);
    }

    static Func<object, bool> And(Func<object, bool>? first, Func<object, bool> second) =>
        first is null ? second : target => first(target) && second(target);

    /// <summary>Whether this field passes its runtime visibility rules for every represented owner.</summary>
    public bool IsVisible => (_visibilityCondition is null || EvaluateCondition(_visibilityCondition))
        && (_sources is null || _sources.All(static source => source.IsVisible));

    bool EvaluateCondition(Func<object, bool> condition)
    {
        if (_sources is { } sources)
        {
            return sources.All(source => source.EvaluateCondition(condition));
        }

        try
        {
            return condition(Target);
        }
        catch (Exception ex)
        {
            Options.Report(FormFailureKind.Condition, Target, Name, ex);
            return false;
        }
    }
}
