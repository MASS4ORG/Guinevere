namespace Autoformers;

/// <summary>Runs a field's required and typed validators and reports their results without writing anything.</summary>
public sealed partial class FormField
{
    bool HasInvalidCandidate(object? value)
    {
        if (_required is not null && IsRequiredMissing(value))
        {
            return true;
        }

        return HasValidatorResolutionFailure() || HasInvalidValidatorCandidate(value);
    }

    bool HasValidatorResolutionFailure() => _validatorFailures is { Count: > 0 };

    bool HasInvalidValidatorCandidate(object? value)
    {
        if (_validators is null)
        {
            return false;
        }

        foreach (var validator in _validators)
        {
            try
            {
                if (!validator.Check(Target, value, validator.Message).IsValid)
                {
                    return true;
                }
            }
            catch (Exception ex)
            {
                Options.Report(FormFailureKind.Validation, Target, Name, ex);
                return true;
            }
        }
        return false;
    }

    internal void AddValidator(Func<object, object?, bool> validator, string message, string name = "typed rule",
        ValidationSeverity severity = ValidationSeverity.Information) =>
        AddValidator(new FieldValidator((owner, value, _) => new ValidatorOutcome(validator(owner, value)), message,
            name, severity));

    void AddValidator(FieldValidator validator) => (_validators ??= []).Add(validator);

    /// <summary>The validation severity an attribute's message type is shown as; a plain box is information.</summary>
    internal static ValidationSeverity SeverityOf(InfoBoxType type) => type switch
    {
        InfoBoxType.Warning => ValidationSeverity.Warning,
        InfoBoxType.Error => ValidationSeverity.Error,
        _ => ValidationSeverity.Information,
    };

    /// <summary>A bound validator and the text and severity it shows when it fails.</summary>
    /// <param name="Check">Decides whether a value is valid.</param>
    /// <param name="Message">The failure text, or a <c>$member</c> reference when resolving members.</param>
    /// <param name="Name">The validator's name in results.</param>
    /// <param name="Severity">The severity unless the validator sets another.</param>
    /// <param name="ResolvesMember">Whether <paramref name="Message"/> may name a member to read.</param>
    sealed record FieldValidator(ValidatorResolver.Check Check, string Message, string Name,
        ValidationSeverity Severity, bool ResolvesMember = false);

    internal IReadOnlyList<string> ValidationMessages() => Validate()
        .Where(static result => !result.IsRequired)
        .Select(static result => result.Message)
        .Distinct(StringComparer.Ordinal).ToArray();

    /// <summary>Runs the field's validators and returns headless results with member and owner identity.</summary>
    [PublicAPI]
    public IReadOnlyList<FormValidationResult> Validate()
    {
        if (_sources is { } sources)
        {
            return sources.SelectMany(static source => source.Validate()).ToArray();
        }

        if (!HasValidationRules())
        {
            return [];
        }

        var value = GetValue();
        var results = GetResolutionFailures();
        AddRequiredFailure(results, value);
        AddValidatorFailures(results, value);
        return results;
    }

    bool HasValidationRules() => _validators is not null || _validatorFailures is not null || _required is not null;

    List<FormValidationResult> GetResolutionFailures() => _validatorFailures is null ? [] :
        [.. _validatorFailures.Select(message => new FormValidationResult(Target, Name, "validator resolution",
            ValidationSeverity.Error, message))];

    void AddRequiredFailure(List<FormValidationResult> results, object? value)
    {
        if (_required is not null && IsRequiredMissing(value))
        {
            results.Add(new FormValidationResult(Target, Name, "Required", SeverityOf(_required.MessageType),
                _required.Message is { } message ? PresentationMember.Text(this, message) : $"{Label} is required")
            { IsRequired = true });
        }
    }

    void AddValidatorFailures(List<FormValidationResult> results, object? value)
    {
        if (_validators is null)
        {
            return;
        }
        foreach (var validator in _validators)
        {
            try
            {
                var message = validator.ResolvesMember ? PresentationMember.Text(this, validator.Message)
                    : validator.Message;
                var outcome = validator.Check(Target, value, message);
                if (!outcome.IsValid)
                {
                    results.Add(new FormValidationResult(Target, Name, validator.Name,
                        outcome.Severity ?? validator.Severity, outcome.Message ?? message));
                }
            }
            catch (Exception ex)
            {
                Options.Report(FormFailureKind.Validation, Target, Name, ex);
                results.Add(new FormValidationResult(Target, Name, validator.Name, ValidationSeverity.Error,
                    $"Validation failed for {Label}: {ExceptionMessage(ex)}"));
            }
        }
    }

    static bool IsRequiredMissing(object? value) => value switch
    {
        null => true,
        string text => string.IsNullOrWhiteSpace(text),
        ICollection collection => collection.Count == 0,
        _ => false,
    };

    static string ExceptionMessage(Exception exception) =>
        exception is TargetInvocationException { InnerException: { } inner } ? inner.Message : exception.Message;
}
