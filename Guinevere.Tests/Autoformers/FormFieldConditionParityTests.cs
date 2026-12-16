using Autoformers;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>
/// Checks that attribute conditions and fluent rules decide visibility and editability the same way, for one
/// object and for the combined fields of a multi-object form.
/// </summary>
public sealed class FormFieldConditionParityTests
{
    static readonly (Mode Mode, bool Referenced)[] States =
    [
        (Mode.Basic, false), (Mode.Basic, true), (Mode.Advanced, false), (Mode.Advanced, true),
    ];

    static readonly Action<FormRuleBuilder<RuleModel>> ConditionRules = static rules =>
    {
        rules.For(static owner => owner.ShowWhenAdvanced).ShowIf(static owner => owner.Mode == Mode.Advanced);
        rules.For(static owner => owner.HideWhenAdvanced).HideIf(static owner => owner.Mode == Mode.Advanced);
        rules.For(static owner => owner.EnableWhenAdvanced).EnableIf(static owner => owner.Mode == Mode.Advanced);
        rules.For(static owner => owner.DisableWhenAdvanced).DisableIf(static owner => owner.Mode == Mode.Advanced);
        rules.For(static owner => owner.ShowWhenReferenced).ShowIf(static owner => owner.Reference is not null);
        rules.For(static owner => owner.HideWhenReferenced).HideIf(static owner => owner.Reference is not null);
    };

    public enum Mode { Basic, Advanced }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class AttributeModel
    {
        public Mode Mode { get; set; }
        public object? Reference { get; set; }
        [ShowIf(nameof(Mode), Mode.Advanced)] public int ShowWhenAdvanced { get; set; }
        [HideIf(nameof(Mode), Mode.Advanced)] public int HideWhenAdvanced { get; set; }
        [EnableIf(nameof(Mode), Mode.Advanced)] public int EnableWhenAdvanced { get; set; }
        [DisableIf(nameof(Mode), Mode.Advanced)] public int DisableWhenAdvanced { get; set; }
        [ShowIf(nameof(Reference))] public int ShowWhenReferenced { get; set; }
        [HideIf(nameof(Reference))] public int HideWhenReferenced { get; set; }
    }

    sealed class RuleModel
    {
        public Mode Mode { get; set; }
        public object? Reference { get; set; }
        public int ShowWhenAdvanced { get; set; }
        public int HideWhenAdvanced { get; set; }
        public int EnableWhenAdvanced { get; set; }
        public int DisableWhenAdvanced { get; set; }
        public int ShowWhenReferenced { get; set; }
        public int HideWhenReferenced { get; set; }
    }

    /// <summary>The visibility and editability each conditional member must show for one owner's state.</summary>
    static Dictionary<string, (bool Visible, bool ReadOnly)> Expected(Mode mode, bool referenced) => new()
    {
        [nameof(AttributeModel.ShowWhenAdvanced)] = (mode == Mode.Advanced, false),
        [nameof(AttributeModel.HideWhenAdvanced)] = (mode != Mode.Advanced, false),
        [nameof(AttributeModel.EnableWhenAdvanced)] = (true, mode != Mode.Advanced),
        [nameof(AttributeModel.DisableWhenAdvanced)] = (true, mode == Mode.Advanced),
        [nameof(AttributeModel.ShowWhenReferenced)] = (referenced, false),
        [nameof(AttributeModel.HideWhenReferenced)] = (!referenced, false),
    };

    static object? Reference(bool referenced) => referenced ? new object() : null;

    static Dictionary<string, FormField> Fields(FormModel model) =>
        model.Sections.Single().Fields.ToDictionary(static field => field.Name);

    [Theory]
    [InlineData(Mode.Basic, false)]
    [InlineData(Mode.Basic, true)]
    [InlineData(Mode.Advanced, false)]
    [InlineData(Mode.Advanced, true)]
    public void AttributeAndFluentRulesAgreeForOneObject(Mode mode, bool referenced)
    {
        var attributes = new AttributeModel { Mode = mode, Reference = Reference(referenced) };
        var rules = new RuleModel { Mode = mode, Reference = Reference(referenced) };
        var attributeFields = Fields(FormBuilder.Build(attributes));
        var fluentFields = Fields(FormBuilder.Build(rules, ConditionRules));

        foreach (var (name, expected) in Expected(mode, referenced))
        {
            Assert.Equal(expected, (attributeFields[name].IsVisible, attributeFields[name].IsReadOnly));
            Assert.Equal(expected, (fluentFields[name].IsVisible, fluentFields[name].IsReadOnly));
        }
    }

    [Fact]
    public void ConditionsFollowLiveOwnerStateWithoutRebuilding()
    {
        var attributes = new AttributeModel { Mode = Mode.Basic };
        var rules = new RuleModel { Mode = Mode.Basic };
        var attributeShown = Fields(FormBuilder.Build(attributes))[nameof(AttributeModel.ShowWhenAdvanced)];
        var fluentShown = Fields(FormBuilder.Build(rules, ConditionRules))[nameof(RuleModel.ShowWhenAdvanced)];

        Assert.False(attributeShown.IsVisible);
        Assert.False(fluentShown.IsVisible);
        attributes.Mode = Mode.Advanced;
        rules.Mode = Mode.Advanced;
        Assert.True(attributeShown.IsVisible);
        Assert.True(fluentShown.IsVisible);
    }

    public static TheoryData<Mode, bool, Mode, bool> OwnerPairs()
    {
        var data = new TheoryData<Mode, bool, Mode, bool>();
        foreach (var first in States)
        {
            foreach (var second in States)
            {
                data.Add(first.Mode, first.Referenced, second.Mode, second.Referenced);
            }
        }
        return data;
    }

    /// <summary>
    /// A combined field is visible only when every owner shows it and read-only when any owner refuses edits,
    /// and both rule styles give the same answer for each pair of owner states.
    /// </summary>
    [Theory]
    [MemberData(nameof(OwnerPairs))]
    public void CombinedFieldsAgreeAcrossOwnersForBothRuleStyles(Mode firstMode, bool firstReferenced,
        Mode secondMode, bool secondReferenced)
    {
        var attributeOwners = new[]
        {
            new AttributeModel { Mode = firstMode, Reference = Reference(firstReferenced) },
            new AttributeModel { Mode = secondMode, Reference = Reference(secondReferenced) },
        };
        var ruleOwners = new[]
        {
            new RuleModel { Mode = firstMode, Reference = Reference(firstReferenced) },
            new RuleModel { Mode = secondMode, Reference = Reference(secondReferenced) },
        };
        var attributeForms = attributeOwners.Select(owner => Fields(FormBuilder.Build(owner))).ToArray();
        var ruleForms = ruleOwners.Select(owner => Fields(FormBuilder.Build(owner, ConditionRules))).ToArray();
        var firstExpected = Expected(firstMode, firstReferenced);
        var secondExpected = Expected(secondMode, secondReferenced);

        foreach (var (name, first) in firstExpected)
        {
            var second = secondExpected[name];
            var expected = (Visible: first.Visible && second.Visible, ReadOnly: first.ReadOnly || second.ReadOnly);
            var attribute = FormField.Combine([attributeForms[0][name], attributeForms[1][name]]);
            var fluent = FormField.Combine([ruleForms[0][name], ruleForms[1][name]]);

            Assert.Equal(expected, (attribute.IsVisible, attribute.IsReadOnly));
            Assert.Equal(expected, (fluent.IsVisible, fluent.IsReadOnly));

            if (expected.ReadOnly)
            {
                var before = attributeForms.Select(form => form[name].GetValue()).ToArray();
                Assert.False(attribute.SetValue(99));
                Assert.False(fluent.SetValue(99));
                Assert.Equal(before, attributeForms.Select(form => form[name].GetValue()));
            }
        }
    }

    [Fact]
    public void CombinedVisibilityFollowsEachOwnerWithoutRebuilding()
    {
        var first = new AttributeModel { Mode = Mode.Basic };
        var second = new AttributeModel { Mode = Mode.Basic };
        var shown = FormField.Combine([
            Fields(FormBuilder.Build(first))[nameof(AttributeModel.ShowWhenAdvanced)],
            Fields(FormBuilder.Build(second))[nameof(AttributeModel.ShowWhenAdvanced)],
        ]);

        Assert.False(shown.IsVisible);
        first.Mode = Mode.Advanced;
        Assert.False(shown.IsVisible);
        second.Mode = Mode.Advanced;
        Assert.True(shown.IsVisible);
    }
}
