using Autoformers;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class FormFieldTests
{
    [Fact]
    public void FieldDescribesItsMember()
    {
        var target = new Model();
        var field = Field(target, nameof(Model.MaxResolution));

        Assert.Same(target, field.Target);
        Assert.Equal(nameof(Model.MaxResolution), field.Name);
        Assert.Equal("Max Resolution", field.Label);
        Assert.Equal(typeof(int), field.ValueType);
        Assert.NotNull(field.Metadata);
        Assert.Null(field.CollectionMember);
        Assert.Equal(-1, field.CollectionIndex);
        Assert.Equal(7, field.GetValue());
    }

    [Fact]
    public void ForMemberRejectsNullArguments()
    {
        var member = typeof(Model).GetProperty(nameof(Model.Name))!;

        Assert.Throws<ArgumentNullException>(() => FormField.ForMember(null!, new Model()));
        Assert.Throws<ArgumentNullException>(() => FormField.ForMember(member, null!));
    }

    [Fact]
    public void ReadOnlyAttributeMakesFieldReadOnly()
    {
        var target = new Model();
        var field = Field(target, nameof(Model.Locked));

        Assert.True(field.IsReadOnly);
        Assert.False(field.SetValue(5));
        Assert.Equal(1, target.Locked);
    }

    [Fact]
    public void GetOnlyPropertyIsReadOnly()
    {
        var field = Field(new Model(), nameof(Model.Computed));

        Assert.True(field.IsReadOnly);
        Assert.False(field.SetValue(3));
    }

    [Fact]
    public void ReadonlyFieldIsReadOnly()
    {
        var target = new Model();
        var field = Field(target, nameof(Model.Frozen));

        Assert.True(field.IsReadOnly);
        Assert.False(field.SetValue(9));
        Assert.Equal(1, target.Frozen);
    }

    [Fact]
    public void ReadOnlyFormMakesEveryFieldReadOnly()
    {
        var target = new Model();
        var field = Field(target, nameof(Model.Name), new FormOptions { ReadOnly = true });

        Assert.True(field.IsReadOnly);
        Assert.False(field.SetValue("changed"));
        Assert.Equal("start", target.Name);
    }

    [Fact]
    public void RangeExposesBoundsAndIsNullWithoutAttribute()
    {
        var model = new Model();

        Assert.Equal((0f, 10f), Field(model, nameof(Model.Volume)).Range);
        Assert.Null(Field(model, nameof(Model.Name)).Range);
    }

    [Fact]
    public void AttributeLookupFindsMemberAttributes()
    {
        var field = Field(new Model(), nameof(Model.Volume));

        Assert.Equal("Loudness", field.Attribute<TooltipAttribute>()?.Text);
        Assert.Null(field.Attribute<ExpandAttribute>());
    }

    [Fact]
    public void MetadataGroupsAttributesByPurpose()
    {
        var metadata = MemberMetadata.For(typeof(Model).GetField(nameof(Model.Grouped))!);

        Assert.Equal(5, metadata.Attributes.Count);
        Assert.IsType<ShowAttribute>(Assert.Single(metadata.Visibility));
        Assert.Equal(2, metadata.Layout.Count);
        Assert.IsType<ReadOnlyAttribute>(Assert.Single(metadata.Validation));
        Assert.IsType<NumericUpDownAttribute>(Assert.Single(metadata.RenderingHints));
        Assert.Equal(3, metadata.Priority);
        Assert.Single(metadata.GetAttributes<ExpandAttribute>());
        Assert.Same(metadata, MemberMetadata.For(typeof(Model).GetField(nameof(Model.Grouped))!));
    }

    [Fact]
    public void MetadataIncludesMaximumValueAsAValidationRule()
    {
        var metadata = MemberMetadata.For(typeof(Model).GetProperty(nameof(Model.Capped))!);

        Assert.IsType<MaxValueAttribute>(Assert.Single(metadata.Validation));
    }

    [Fact]
    public void MetadataRejectsMembersOtherThanFieldsAndProperties()
    {
        var method = typeof(Model).GetMethod(nameof(ToString))!;

        Assert.Throws<ArgumentNullException>(() => MemberMetadata.For(null!));
        Assert.Throws<ArgumentException>(() => MemberMetadata.For(method));
    }

    [Fact]
    public void DisplayFieldReadsCalculatedValueAndRefusesWrites()
    {
        var target = new Model();
        var field = FormField.Display("Total", target, () => target.MaxResolution * 2);

        Assert.Equal("Total", field.Label);
        Assert.Equal(typeof(int), field.ValueType);
        Assert.Equal(14, field.GetValue());
        target.MaxResolution = 8;
        Assert.Equal(16, field.GetValue());
        Assert.True(field.IsReadOnly);
        Assert.False(field.SetValue(1));
        Assert.Null(field.Metadata);
        Assert.Null(field.Range);
        Assert.Null(field.Attribute<TooltipAttribute>());
    }

    [Fact]
    public void TouchNotifiesWithTarget()
    {
        var target = new Model();
        var notified = new List<object>();
        var field = Field(target, nameof(Model.Name), new FormOptions { MutationNotifier = notified.Add });

        field.Touch();

        Assert.Equal([target], notified);
    }

    [Fact]
    public void TouchWithoutNotifierDoesNothing()
    {
        Field(new Model(), nameof(Model.Name)).Touch();
    }

    [Theory]
    [InlineData("MaxResolution", "Max Resolution")]
    [InlineData("maxResolution", "Max Resolution")]
    [InlineData("HTTPServer", "HTTPServer")]
    [InlineData("x", "X")]
    [InlineData("", "")]
    public void HumanizeSplitsWordsAtCaseChanges(string name, string expected)
    {
        Assert.Equal(expected, FormField.Humanize(name));
    }

    [Fact]
    public void LabelTextOverridesTheNameForFieldsAndProperties()
    {
        var target = new Model();
        var property = Field(target, nameof(Model.CustomLabel));
        var field = Field(target, nameof(Model.CustomField));

        Assert.Equal("Custom property", property.Label);
        Assert.Equal("Custom field", field.Label);
        Assert.Contains(property.Metadata!.RenderingHints, static attribute => attribute is LabelTextAttribute);
        Assert.Equal("Max Resolution", Field(target, nameof(Model.MaxResolution)).Label);
    }

    [Fact]
    public void TypedVisibilityRuleAppliesToEveryCombinedOwner()
    {
        var first = new Model { Visible = true };
        var second = new Model { Visible = false };
        var field = FormField.Combine([
            Field(first, nameof(Model.Name)),
            Field(second, nameof(Model.Name)),
        ]).ShowIf<Model>(static model => model.Visible);

        Assert.False(field.IsVisible);
        second.Visible = true;
        Assert.True(field.IsVisible);
    }

    [Fact]
    public void TypedEnableRuleDisablesEditingWhenFalse()
    {
        var target = new Model();
        var field = Field(target, nameof(Model.Name)).EnableIf<Model>(static model => model.Visible);

        Assert.True(field.IsReadOnly);
        target.Visible = true;
        Assert.False(field.IsReadOnly);
    }

    [Fact]
    public void ReadOnlyConditionReportsFailureAndFailsClosed()
    {
        List<FormFailure> failures = [];
        var field = Field(new Model(), nameof(Model.Name), new FormOptions
        {
            ReadOnlyCondition = static () => throw new InvalidOperationException("condition failed"),
            FailureReporter = failures.Add,
        });

        Assert.True(field.IsReadOnly);
        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Condition, failure.Kind);
        Assert.Equal("condition failed", failure.Exception.Message);
    }

    [Fact]
    public void InvalidMetadataConditionsHideOrDisableTheirField()
    {
        List<FormFailure> failures = [];
        var model = new InvalidConditionModel();
        var options = new FormOptions { FailureReporter = failures.Add };
        var hidden = Field(model, nameof(InvalidConditionModel.Hidden), options);
        var disabled = Field(model, nameof(InvalidConditionModel.Disabled), options);

        Assert.False(hidden.IsVisible);
        Assert.True(disabled.IsReadOnly);
        Assert.Equal(2, failures.Count(static failure => failure.Kind == FormFailureKind.Condition));
    }

    [Fact]
    public void CombinedEnableRuleRequiresEveryOwnerToBeEnabled()
    {
        var first = new Model { Visible = true };
        var second = new Model { Visible = false };
        var field = FormField.Combine([
            Field(first, nameof(Model.Name)),
            Field(second, nameof(Model.Name)),
        ]).EnableIf<Model>(static model => model.Visible);

        Assert.True(field.IsReadOnly);
        second.Visible = true;
        Assert.False(field.IsReadOnly);
    }

    [Fact]
    public void RenderContextKeepsVisibilityAndReadOnlyStableAcrossPasses()
    {
        var target = new Model { Visible = true };
        var field = Field(target, nameof(Model.Name))
            .ShowIf<Model>(static model => model.Visible)
            .EnableIf<Model>(static model => model.Visible);
        var context = new FormRenderContext();

        Assert.True(context.IsVisible("name", field, Pass.Pass1Build));
        Assert.False(context.IsReadOnly("name", field, Pass.Pass1Build));
        target.Visible = false;
        Assert.True(context.IsVisible("name", field, Pass.Pass2Render));
        Assert.False(context.IsReadOnly("name", field, Pass.Pass2Render));
        Assert.False(context.IsVisible("name", field, Pass.Pass1Build));
        Assert.True(context.IsReadOnly("name", field, Pass.Pass1Build));
    }

    [Fact]
    public void WriteStoresValueAndNotifiesOnce()
    {
        var target = new Model();
        var notified = new List<object>();
        var field = Field(target, nameof(Model.Name), new FormOptions { MutationNotifier = notified.Add });

        Assert.True(field.SetValue("changed"));

        Assert.Equal("changed", target.Name);
        Assert.Equal([target], notified);
    }

    [Fact]
    public void WriteToPublicFieldStoresValue()
    {
        var target = new Model();

        Assert.True(Field(target, nameof(Model.Grouped)).Metadata!.IsReadOnly);
        Assert.True(Field(target, nameof(Model.Count)).SetValue(4));
        Assert.Equal(4, target.Count);
    }

    [Fact]
    public void WritingEqualValueIsANoOp()
    {
        var target = new Model();
        var notified = new List<object>();
        var field = Field(target, nameof(Model.Name), new FormOptions { MutationNotifier = notified.Add });

        Assert.False(field.SetValue("start"));
        Assert.Empty(notified);
    }

    [Fact]
    public void NullIsRejectedForReferenceTypesByDefault()
    {
        var target = new Model();

        Assert.False(Field(target, nameof(Model.Name)).SetValue(null));
        Assert.Equal("start", target.Name);
    }

    [Fact]
    public void NullIsRejectedForValueTypesByDefault()
    {
        Assert.False(Field(new Model(), nameof(Model.Count)).SetValue(null));
    }

    [Fact]
    public void NumericBoundAcceptsConvertibleCandidatesAndLeavesUnconvertibleValuesUntouched()
    {
        var target = new Model();
        var field = Field(target, nameof(Model.Capped));

        Assert.True(field.SetValue("7"));
        Assert.Equal(7, target.Capped);
        Assert.False(field.SetValue("not a number"));
        Assert.Equal(7, target.Capped);
    }

    [Fact]
    public void NullIsAcceptedForNullableValueTypesByDefault()
    {
        var target = new Model();

        Assert.True(Field(target, nameof(Model.Optional)).SetValue(null));
        Assert.Null(target.Optional);
    }

    [Fact]
    public void AcceptsNullOverridesDefaultRule()
    {
        var target = new Model();
        var allowStrings = new FormOptions { AcceptsNull = static type => type == typeof(string) };
        var allowNothing = new FormOptions { AcceptsNull = static _ => false };

        Assert.False(Field(target, nameof(Model.Optional), allowNothing).SetValue(null));
        Assert.True(Field(target, nameof(Model.Name), allowStrings).SetValue(null));
        Assert.Null(target.Name);
    }

    [Fact]
    public void ThrowingSetterReportsWriteFailureAndReturnsFalse()
    {
        var target = new Model();
        var notified = new List<object>();
        var failures = new List<FormFailure>();
        var options = new FormOptions { MutationNotifier = notified.Add, FailureReporter = failures.Add };

        Assert.False(Field(target, nameof(Model.Guarded), options).SetValue(-1));

        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Write, failure.Kind);
        Assert.Same(target, failure.Target);
        Assert.Equal(nameof(Model.Guarded), failure.Member);
        Assert.IsType<ArgumentOutOfRangeException>(failure.Exception);
        Assert.Empty(notified);
    }

    [Fact]
    public void ThrowingGetterReportsReadFailureAndReadsNull()
    {
        var target = new Model();
        var failures = new List<FormFailure>();
        var field = Field(target, nameof(Model.Fragile), new FormOptions { FailureReporter = failures.Add });
        target.Broken = true;

        Assert.Null(field.GetValue());

        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Read, failure.Kind);
        Assert.Equal(nameof(Model.Fragile), failure.Member);
        Assert.IsType<InvalidOperationException>(failure.Exception);
    }

    [Fact]
    public void ThrowingGetterDuringWriteReportsReadFailure()
    {
        var target = new Model();
        var failures = new List<FormFailure>();
        var field = Field(target, nameof(Model.Fragile), new FormOptions { FailureReporter = failures.Add });
        target.Broken = true;

        Assert.False(field.SetValue(2));

        Assert.Equal(FormFailureKind.Read, Assert.Single(failures).Kind);
    }

    [Fact]
    public void FailuresWithoutReporterAreDiscarded()
    {
        var target = new Model { Broken = true };

        Assert.Null(Field(target, nameof(Model.Fragile)).GetValue());
        Assert.False(Field(target, nameof(Model.Guarded)).SetValue(-1));
    }

    static FormField Field(object target, string name, FormOptions? options = null) =>
        FormField.ForMember(target.GetType().GetMember(name,
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)[0], target, options);

    sealed class Model
    {
        [LabelText("Custom property")] public int CustomLabel { get; set; }
        [LabelText("Custom field")] public int CustomField = 0;
        public string? Name { get; set; } = "start";
        public int MaxResolution { get; set; } = 7;
        public int Count = 0;
        public int? Optional { get; set; } = 3;
        [ReadOnly] public int Locked { get; set; } = 1;
        public int Computed => 2;
        [Show] public readonly int Frozen = 1;
        [Range(0, 10), Tooltip("Loudness")] public float Volume { get; set; }
        [MaxValue(10)] public int Capped { get; set; }
        [Show, SetOrder(3), Expand, ReadOnly, NumericUpDown] public int Grouped = 0;
        public bool Broken;
        public bool Visible;

        public int Guarded
        {
            get => 0;
            set => ArgumentOutOfRangeException.ThrowIfNegative(value);
        }

        public int Fragile
        {
            get => Broken ? throw new InvalidOperationException() : 1;
            set => _ = value;
        }
    }

    sealed class InvalidConditionModel
    {
        [ShowIf("MissingCondition")] public string Hidden { get; set; } = "hidden";
        [EnableIf("MissingCondition")] public string Disabled { get; set; } = "disabled";
    }
}
