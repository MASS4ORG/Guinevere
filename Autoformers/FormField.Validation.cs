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

        foreach (var (isValid, _, _, _) in _validators)
        {
            try
            {
                if (!isValid(Target, value))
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
        (_validators ??= []).Add((validator, message, name, severity));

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
            results.Add(new FormValidationResult(Target, Name, "Required", ValidationSeverity.Error,
                _required.Message ?? $"{Label} is required")
            { IsRequired = true });
        }
    }

    void AddValidatorFailures(List<FormValidationResult> results, object? value)
    {
        if (_validators is null)
        {
            return;
        }
        foreach (var (isValid, message, name, severity) in _validators)
        {
            try
            {
                if (!isValid(Target, value))
                {
                    results.Add(new FormValidationResult(Target, Name, name, severity, message));
                }
            }
            catch (Exception ex)
            {
                Options.Report(FormFailureKind.Validation, Target, Name, ex);
                results.Add(new FormValidationResult(Target, Name, name, ValidationSeverity.Error,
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
