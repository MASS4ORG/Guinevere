using Autoformers;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public sealed class FormCoverageAuditTests
{
    [Fact]
    public void RequiredAndUnresolvedValidatorsRejectCandidatesBeforeCommit()
    {
        var required = FormBuilder.Build(new RequiredModel(),
            new FormOptions { ValidationPolicy = FormValidationPolicy.StageUntilCommit })
            .Sections.Single().Fields.Single();

        Assert.True(required.SetValue("  "));
        Assert.False(required.Commit());

        var failures = new List<FormFailure>();
        var unresolved = FormBuilder.Build(new UnresolvedModel(),
            new FormOptions
            {
                ValidationPolicy = FormValidationPolicy.RejectInvalid,
                FailureReporter = failures.Add
            }).Sections.Single().Fields.Single();

        Assert.False(unresolved.SetValue(2));
        Assert.Contains(failures, static failure => failure.Kind == FormFailureKind.Validation);
    }

    [Fact]
    public void TypedRuleSelectorRejectsNullComputedAndNestedMembers()
    {
        var rules = new FormRuleBuilder<RuleModel>();

        Assert.Throws<ArgumentNullException>(() => rules.For<int>(null!));
        Assert.Throws<ArgumentException>(() => rules.For(static model => model.Value + 1));
        Assert.Throws<ArgumentException>(() => rules.For(static model => model.Child.Value));
        Assert.IsType<FormMemberRuleBuilder<RuleModel, int>>(rules.For(static model => model.Value));
    }

    [Fact]
    public void CollectionCallbackResolutionReportsInvalidAndAmbiguousSignatures()
    {
        var invalidFailures = new List<FormFailure>();
        var invalid = new InvalidCallbackModel();
        var invalidField = FormField.ForMember(typeof(InvalidCallbackModel).GetProperty(nameof(invalid.Values))!,
            invalid, new FormOptions { FailureReporter = invalidFailures.Add });
        Assert.Contains(invalidFailures, static failure => failure.Kind == FormFailureKind.Callback);
        Assert.True(CollectionField.TryCreate(invalidField)!.Add());

        var ambiguousFailures = new List<FormFailure>();
        var ambiguous = new AmbiguousCallbackModel();
        _ = FormField.ForMember(typeof(AmbiguousCallbackModel).GetProperty(nameof(ambiguous.Values))!, ambiguous,
            new FormOptions { FailureReporter = ambiguousFailures.Add });
        Assert.Contains(ambiguousFailures, static failure => failure.Kind == FormFailureKind.Callback);
    }

    [Fact]
    public void MaximumBelowRangeMinimumMakesTheFieldReadOnlyAndReportsValidationFailure()
    {
        var failures = new List<FormFailure>();
        var model = new ConflictingMaximumModel();
        var field = FormField.ForMember(typeof(ConflictingMaximumModel).GetProperty(nameof(model.Value))!, model,
            new FormOptions { FailureReporter = failures.Add });

        Assert.False(field.SetValue(10));
        Assert.Contains(failures, static failure => failure.Kind == FormFailureKind.Validation);
    }

    [Fact]
    public void CombinedRejectedWriteChecksEverySourceAndMemberWriterReportsCallbackFailures()
    {
        var first = new RuleModel { Value = 1 };
        var second = new RuleModel { Value = 2 };
        var options = new FormOptions { ValidationPolicy = FormValidationPolicy.RejectInvalid };
        var firstField = FormBuilder.Build(first, static rules => rules.For(static model => model.Value)
            .Validate(static (_, value) => value >= 0, "Must be nonnegative."), options)
            .Sections.Single().Fields.Single(static field => field.Name == nameof(RuleModel.Value));
        var secondField = FormBuilder.Build(second, static rules => rules.For(static model => model.Value)
            .Validate(static (_, value) => value >= 0, "Must be nonnegative."), options)
            .Sections.Single().Fields.Single(static field => field.Name == nameof(RuleModel.Value));
        var combined = FormField.Combine([firstField, secondField]);

        Assert.False(combined.SetValue(-1));
        Assert.Equal(1, first.Value);
        Assert.Equal(2, second.Value);

        var model = new WriterModel();
        var failures = new List<FormFailure>();
        var writerOptions = new FormOptions { FailureReporter = failures.Add };
        var metadata = MemberMetadata.For(typeof(WriterModel).GetProperty(nameof(WriterModel.Value))!);
        Assert.True(MemberWriter.TrySet(metadata, model, "updated", writerOptions,
            static (_, _) => throw new InvalidOperationException("callback failed")));
        Assert.Equal("updated", model.Value);
        Assert.Contains(failures, static failure => failure.Kind == FormFailureKind.Callback);

        var getOnly = MemberMetadata.For(typeof(WriterModel).GetProperty(nameof(WriterModel.ReadOnly))!);
        Assert.False(MemberWriter.TrySet(getOnly, model, "changed", writerOptions));
    }

    sealed class RequiredModel
    {
        [Required] public string Value { get; set; } = "present";
    }

    sealed class UnresolvedModel
    {
        [ValidateInput("MissingValidator")] public int Value { get; set; } = 1;
    }

    sealed class RuleModel
    {
        public int Value { get; set; }
        public ChildModel Child { get; set; } = new();
    }

    sealed class ChildModel { public int Value { get; set; } }

    sealed class InvalidCallbackModel
    {
        [OnCollectionChanged(nameof(OnChanged))] public List<int> Values { get; set; } = [];
        void OnChanged(int value) { _ = value; }
    }

    sealed class AmbiguousCallbackModel
    {
        [OnCollectionChanged(nameof(OnChanged))] public List<int> Values { get; set; } = [];
        void OnChanged() { }
        void OnChanged(CollectionChange change) { _ = change; }
    }

    sealed class ConflictingMaximumModel
    {
        [Range(10, 20), MaxValue(5)] public int Value { get; set; }
    }

    sealed class WriterModel
    {
        public string Value { get; set; } = "initial";
        public string ReadOnly => "fixed";
    }
}
