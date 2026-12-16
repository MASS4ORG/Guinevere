using System.Globalization;

namespace Autoformers;

/// <summary>Writes and stages values under the form's validation policy, and commits staged values and collection entries.</summary>
public sealed partial class FormField
{
    /// <summary>
    /// Writes a value, notifying the consumer that the target changed so dirty state and any live views
    /// follow.
    /// </summary>
    /// <param name="value">The value to write.</param>
    /// <returns>True if the write succeeded.</returns>
    public bool SetValue(object? value)
    {
        if (IsReadOnly || _minimumFailure is not null || _maximumFailure is not null)
        {
            return false;
        }

        // A shared field leaves a member-bounded [Range] to each owner, which reads its own limits.
        if (_sources is null && HasRangeGetter && !TryClampToRange(ref value))
        {
            return false;
        }

        if (!TryPrepareNumericCandidate(value, out var candidate))
        {
            return SetValidatedValue(candidate);
        }

        // A shared field with member bounds leaves clamping to each owner, which reads its own bounds.
        if (_sources is not null && HasMemberBound)
        {
            return SetValidatedValue(candidate);
        }

        return TryResolveBounds(out var minimum, out var maximum)
            && SetValidatedValue(ClampNumericCandidate(candidate!, minimum, maximum));
    }

    bool TryPrepareNumericCandidate(object? value, out object? candidate)
    {
        candidate = value;
        if (value is null || _minimum is null && _maximum is null
            || !TryConvertNumericCandidate(value, out var converted))
        {
            return false;
        }

        candidate = converted;
        return true;
    }

    bool TryConvertNumericCandidate(object value, out object converted)
    {
        var valueType = Nullable.GetUnderlyingType(ValueType) ?? ValueType;
        if (value.GetType() == valueType)
        {
            converted = value;
            return true;
        }

        try
        {
            converted = Convert.ChangeType(value, valueType, CultureInfo.InvariantCulture);
            return true;
        }
        catch (Exception)
        {
            converted = value;
            return false;
        }
    }

    object ClampNumericCandidate(object value, MinValueAttribute? minimum, MaxValueAttribute? maximum)
    {
        if (minimum is not null)
        {
            value = NumericMinimum.Clamp(value, ValueType, minimum, Range);
        }
        return maximum is null ? value : NumericMinimum.ClampMaximum(value, ValueType, maximum, Range);
    }

    bool SetValidatedValue(object? value)
    {
        if (_sources is { } sources && Options.ValidationPolicy == FormValidationPolicy.RejectInvalid
            && sources.Any(source => source.HasInvalidCandidate(value)))
        {
            return false;
        }

        if (Options.ValidationPolicy == FormValidationPolicy.StageUntilCommit)
        {
            return StageValue(value);
        }

        if (Options.ValidationPolicy == FormValidationPolicy.RejectInvalid && HasInvalidCandidate(value))
        {
            return false;
        }

        return _write(value);
    }

    bool StageValue(object? value)
    {
        if (_sources is { } sources)
        {
            StageSources(sources, value);
            return true;
        }

        if (StageWriter is { } stageWriter) { stageWriter(value); }
        else
        {
            _pendingValue = value;
            _hasPendingValue = true;
        }
        return true;
    }

    static void StageSources(IReadOnlyList<FormField> sources, object? value)
    {
        if (sources.All(static source => source.StageWriter is not null))
        {
            foreach (var source in sources) { source.StageWriter!(value); }
            return;
        }

        foreach (var source in sources)
        {
            source._pendingValue = value;
            source._hasPendingValue = true;
        }
    }

    /// <summary>Applies this field's staged value when it passes validation.</summary>
    [PublicAPI]
    public bool Commit()
    {
        if (_sources is { } sources)
        {
            return CommitSources(sources);
        }

        if (HasPendingCollectionEntries()) { return CommitCollectionEntries(); }

        if (!_hasPendingValue)
        {
            return false;
        }

        if (HasInvalidCandidate(_pendingValue))
        {
            return false;
        }

        var pending = _pendingValue;
        if (!_write(pending))
        {
            return false;
        }

        _pendingValue = null;
        _hasPendingValue = false;
        return true;
    }

    bool CommitSources(IReadOnlyList<FormField> sources)
    {
        var staged = sources.SelectMany(static source => source.PendingChanges()).ToArray();
        if (!TryApplyStaged(staged)) { return false; }
        foreach (var source in sources) { source.ClearPendingChanges(); }
        return true;
    }

    IEnumerable<(FormField Field, object? Value)> PendingChanges()
    {
        if (_hasPendingValue) { yield return (this, _pendingValue); }
        foreach (var entry in _pendingCollectionEntries.Values) { yield return entry; }
    }

    void ClearPendingChanges()
    {
        _pendingValue = null;
        _hasPendingValue = false;
        _pendingCollectionEntries.Clear();
    }

    bool HasPendingCollectionEntries() => Options.ValidationPolicy == FormValidationPolicy.StageUntilCommit
        && _pendingCollectionEntries.Count > 0;

    bool CommitCollectionEntries()
    {
        var stagedEntries = _pendingCollectionEntries.Values.ToArray();
        if (!TryApplyStaged(stagedEntries)) { return false; }
        _pendingCollectionEntries.Clear();
        return true;
    }

    static bool TryApplyStaged(IReadOnlyList<(FormField Field, object? Value)> staged)
    {
        if (staged.Count == 0 || staged.Any(static entry => entry.Field.HasInvalidCandidate(entry.Value)))
        {
            return false;
        }

        return WriteAllOrNone(staged);
    }

    /// <summary>Whether validation refuses a whole-value write of <paramref name="value"/> under this field's policy.</summary>
    internal bool RefusesReplacement(object? value) =>
        Options.ValidationPolicy == FormValidationPolicy.RejectInvalid && HasInvalidCandidate(value);

    /// <summary>Writes each value through its field in order; when one write fails, the values already written are restored.</summary>
    internal static bool WriteAllOrNone(IReadOnlyList<(FormField Field, object? Value)> staged)
    {
        var originals = staged.Select(static entry => entry.Field._read()).ToArray();
        for (var index = 0; index < staged.Count; index++)
        {
            if (staged[index].Field._write(staged[index].Value))
            {
                continue;
            }

            for (var rollback = index; rollback >= 0; rollback--)
            {
                staged[rollback].Field._write(originals[rollback]);
            }
            return false;
        }

        return true;
    }

    internal void StageCollectionEntry(FormField field, bool dictionary, object? key, object? value) =>
        _pendingCollectionEntries[new CollectionEntryKey(dictionary, key)] = (field, value);

    internal void ClearStagedCollectionEntries() => _pendingCollectionEntries.Clear();

    readonly record struct CollectionEntryKey(bool IsDictionary, object? Key);
}
