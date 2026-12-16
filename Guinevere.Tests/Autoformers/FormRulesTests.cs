using Autoformers;

namespace Guinevere.Tests.Autoformers;

public sealed class FormRulesTests
{
    [Fact]
    public void TypedDisableConditionTracksOwnerState()
    {
        var model = new Model();
        var field = FormBuilder.Build(model, static rules => rules.For(static owner => owner.Value)
            .DisableIf(static owner => owner.Enabled)).Sections[0].Fields
            .Single(static item => item.Name == nameof(Model.Value));

        Assert.False(field.IsReadOnly);
        model.Enabled = true;
        Assert.True(field.IsReadOnly);
    }
    [Fact]
    public void TypedBuildAppliesHideAndEnableRulesAndSupportsRuleObjects()
    {
        var model = new Model { Enabled = false, Value = 2 };
        var form = FormBuilder.Build(model, static rules => rules.For(static owner => owner.Value)
            .HideIf(static owner => !owner.Enabled)
            .EnableIf(static owner => owner.Enabled));
        var field = Assert.Single(form.Sections).Fields.Single(static candidate => candidate.Name == nameof(Model.Value));

        Assert.False(field.IsVisible);
        Assert.True(field.IsReadOnly);
        model.Enabled = true;
        Assert.True(field.IsVisible);
        Assert.False(field.IsReadOnly);

        model.Enabled = false;
        var interfaceForm = FormBuilder.Build(model, new ValueRules());
        Assert.False(Assert.Single(interfaceForm.Sections).Fields
            .Single(static candidate => candidate.Name == nameof(Model.Value)).IsVisible);
    }

    [Fact]
    public void TypedRulesApplyConditionsAndExposeStructuredValidation()
    {
        var model = new Model { Enabled = false, Value = -1 };
        var form = FormBuilder.Build(model, static rules => rules.For(static owner => owner.Value)
            .ShowIf(static owner => owner.Enabled)
            .Validate(static (_, value) => value >= 0, "Value must be nonnegative."));
        var field = Assert.Single(form.Sections).Fields.Single(static candidate => candidate.Name == nameof(Model.Value));

        Assert.False(field.IsVisible);
        model.Enabled = true;
        Assert.True(field.IsVisible);
        var result = Assert.Single(field.Validate());
        Assert.Same(model, result.Target);
        Assert.Equal(nameof(Model.Value), result.Member);
        Assert.Equal("typed rule", result.Validator);
        Assert.Equal(ValidationSeverity.Information, result.Severity);
        Assert.Equal("Value must be nonnegative.", result.Message);
    }

    [Fact]
    public void RejectPolicyChecksCandidateBeforeMutationOrNotification()
    {
        var model = new Model { Value = 2 };
        var notifications = 0;
        var field = Assert.Single(FormBuilder.Build(model, static rules => rules.For(static owner => owner.Value)
            .Validate(static (_, value) => value >= 0, "Must be nonnegative."),
            new FormOptions
            {
                ValidationPolicy = FormValidationPolicy.RejectInvalid,
                MutationNotifier = _ => notifications++
            }).Sections).Fields
            .Single(static candidate => candidate.Name == nameof(Model.Value));

        Assert.False(field.SetValue(-1));
        Assert.Equal(2, model.Value);
        Assert.Equal(0, notifications);
        Assert.True(field.SetValue(3));
        Assert.Equal(3, model.Value);
        Assert.Equal(1, notifications);
    }

    [Fact]
    public void StagedPolicyCommitsOnlyValidCandidate()
    {
        var model = new Model { Value = 2 };
        var field = Assert.Single(FormBuilder.Build(model, static rules => rules.For(static owner => owner.Value)
            .Validate(static (_, value) => value >= 0, "Must be nonnegative."),
            new FormOptions { ValidationPolicy = FormValidationPolicy.StageUntilCommit }).Sections).Fields
            .Single(static candidate => candidate.Name == nameof(Model.Value));

        Assert.True(field.SetValue(-1));
        Assert.Equal(2, model.Value);
        Assert.False(field.Commit());
        Assert.Equal(2, model.Value);
        Assert.True(field.SetValue(4));
        Assert.True(field.Commit());
        Assert.Equal(4, model.Value);
    }

    [Fact]
    public void StagedMaximumClampsProposalAndCommitsOnlyWhenRequested()
    {
        var model = new MaximumModel { Value = 2 };
        var field = Assert.Single(FormBuilder.Build(model,
            new FormOptions { ValidationPolicy = FormValidationPolicy.StageUntilCommit }).Sections).Fields
            .Single(static candidate => candidate.Name == nameof(MaximumModel.Value));

        Assert.True(field.SetValue(20));
        Assert.Equal(2, model.Value);
        Assert.Equal(5, field.GetValue());
        Assert.True(field.Commit());
        Assert.Equal(5, model.Value);
    }

    [Fact]
    public void StagedPolicyCommitsCollectionEntryEditsThroughItsOwningField()
    {
        var model = new CollectionModel();
        var field = Assert.Single(FormBuilder.Build(model,
            new FormOptions { ValidationPolicy = FormValidationPolicy.StageUntilCommit }).Sections).Fields
            .Single(static candidate => candidate.Name == nameof(CollectionModel.Values));
        var entry = Assert.Single(CollectionField.TryCreate(field)!.Entries());

        Assert.True(entry.SetValue(7));
        Assert.Equal(1, model.Values[0]);
        Assert.True(field.Commit());
        Assert.Equal(7, model.Values[0]);
    }

    [Fact]
    public void StagedCombinedCollectionEntryUsesEverySourceStageWriter()
    {
        var first = new CollectionModel();
        var second = new CollectionModel();
        var options = new FormOptions { ValidationPolicy = FormValidationPolicy.StageUntilCommit };
        var firstOwner = FormBuilder.Build(first, options).Sections.Single().Fields.Single();
        var secondOwner = FormBuilder.Build(second, options).Sections.Single().Fields.Single();
        var firstEntry = Assert.Single(CollectionField.TryCreate(firstOwner)!.Entries());
        var secondEntry = Assert.Single(CollectionField.TryCreate(secondOwner)!.Entries());
        var combined = FormField.Combine([firstEntry, secondEntry]);

        Assert.True(combined.SetValue(8));
        Assert.Equal(1, first.Values[0]);
        Assert.Equal(1, second.Values[0]);
        Assert.True(firstOwner.Commit());
        Assert.True(secondOwner.Commit());
        Assert.Equal(8, first.Values[0]);
        Assert.Equal(8, second.Values[0]);
    }

    [Fact]
    public void CollectionShapeChangeDiscardsStagedIndexEdits()
    {
        var model = new CollectionModel();
        var field = Assert.Single(FormBuilder.Build(model,
            new FormOptions { ValidationPolicy = FormValidationPolicy.StageUntilCommit }).Sections).Fields
            .Single(static candidate => candidate.Name == nameof(CollectionModel.Values));
        var collection = CollectionField.TryCreate(field)!;

        Assert.True(Assert.Single(collection.Entries()).SetValue(7));
        Assert.True(collection.Add());
        Assert.False(field.Commit());

        Assert.Equal([1, 0], model.Values);
    }

    [Fact]
    public void StagedSharedCommitRestoresEarlierOwnersWhenLaterSetterFails()
    {
        var first = new CommitOwner();
        var second = new CommitOwner { ThrowOnWrite = true };
        var options = new FormOptions { ValidationPolicy = FormValidationPolicy.StageUntilCommit };
        var field = FormField.Combine([
            FormField.ForMember(typeof(CommitOwner).GetProperty(nameof(CommitOwner.Value))!, first, options),
            FormField.ForMember(typeof(CommitOwner).GetProperty(nameof(CommitOwner.Value))!, second, options)
        ]);

        Assert.True(field.SetValue(5));
        Assert.False(field.Commit());

        Assert.Equal(1, first.Value);
        Assert.Equal(1, second.Value);
    }

    [Fact]
    public void StagedSharedCommitAppliesEveryOwnerAndRejectsWhenAnyCandidateIsInvalid()
    {
        var first = new Model { Value = 1 };
        var second = new Model { Value = 2 };
        var options = new FormOptions { ValidationPolicy = FormValidationPolicy.StageUntilCommit };
        var fields = new[]
        {
            FormBuilder.Build(first, static rules => rules.For(static owner => owner.Value)
                .Validate(static (_, value) => value >= 0, "Must be nonnegative."), options)
                .Sections.Single().Fields.Single(static field => field.Name == nameof(Model.Value)),
            FormBuilder.Build(second, static rules => rules.For(static owner => owner.Value)
                .Validate(static (_, value) => value >= 0, "Must be nonnegative."), options)
                .Sections.Single().Fields.Single(static field => field.Name == nameof(Model.Value))
        };
        var combined = FormField.Combine(fields);

        Assert.True(combined.SetValue(5));
        Assert.True(combined.Commit());
        Assert.Equal(5, first.Value);
        Assert.Equal(5, second.Value);

        Assert.True(combined.SetValue(-1));
        Assert.False(combined.Commit());
        Assert.Equal(5, first.Value);
        Assert.Equal(5, second.Value);
    }

    [Fact]
    public void RejectPolicyRunsNamedInputValidatorsAgainstTheCandidate()
    {
        var model = new NamedModel { Value = 2 };
        var field = Assert.Single(FormBuilder.Build(model,
            new FormOptions { ValidationPolicy = FormValidationPolicy.RejectInvalid }).Sections).Fields
            .Single(static candidate => candidate.Name == nameof(NamedModel.Value));

        Assert.False(field.SetValue(-1));
        Assert.Equal(2, model.Value);
        Assert.True(field.SetValue(5));
        Assert.Equal(5, model.Value);
    }

    [Fact]
    public void RejectPolicyRunsEveryValidatorForValidCandidateAndFailsClosedWhenOneThrows()
    {
        var model = new Model { Value = 2 };
        var evaluated = 0;
        var options = new FormOptions { ValidationPolicy = FormValidationPolicy.RejectInvalid };
        var field = Assert.Single(FormBuilder.Build(model, rules => rules.For(static owner => owner.Value)
            .Validate((_, value) => value >= 0, "Must be nonnegative.")
            .Validate((_, _) => { evaluated++; return true; }, "Second validator."), options).Sections)
            .Fields.Single(static candidate => candidate.Name == nameof(Model.Value));

        Assert.True(field.SetValue(3));
        Assert.Equal(1, evaluated);
        Assert.Equal(3, model.Value);

        var failures = new List<FormFailure>();
        var throwing = Assert.Single(FormBuilder.Build(model, static rules => rules.For(static owner => owner.Value)
            .Validate(static (_, _) => throw new InvalidOperationException("validator failed"), "Cannot validate."),
            new FormOptions { ValidationPolicy = FormValidationPolicy.RejectInvalid, FailureReporter = failures.Add })
            .Sections).Fields.Single(static candidate => candidate.Name == nameof(Model.Value));

        Assert.False(throwing.SetValue(4));
        Assert.Equal(3, model.Value);
        Assert.Equal(FormFailureKind.Validation, Assert.Single(failures).Kind);
    }

    sealed class Model { public bool Enabled { get; set; } public int Value { get; set; } }
    sealed class ValueRules : IFormRules<Model>
    {
        public void Configure(FormRuleBuilder<Model> rules) => rules.For(static owner => owner.Value)
            .ShowIf(static owner => owner.Enabled);
    }
    sealed class MaximumModel { [MASS4.Attributes.MaxValue(5)] public int Value { get; set; } }
    sealed class CollectionModel { public List<int> Values { get; set; } = [1]; }

    sealed class CommitOwner
    {
        int _value = 1;
        public bool ThrowOnWrite { get; init; }
        public int Value
        {
            get => _value;
            set
            {
                if (ThrowOnWrite && value != 1)
                {
                    throw new InvalidOperationException("write failed");
                }
                _value = value;
            }
        }
    }

    sealed class NamedModel
    {
        [MASS4.Attributes.ValidateInput(nameof(IsValid))]
        public int Value { get; set; }

        public bool IsValid(int candidate) => candidate >= 0;
    }
}
