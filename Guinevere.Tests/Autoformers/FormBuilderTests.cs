using Autoformers;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class FormBuilderTests
{
    [Fact]
    public void PublicReadWriteMembersAreVisible()
    {
        var names = Names(typeof(Visibility));

        Assert.Contains(nameof(Visibility.PublicField), names);
        Assert.Contains(nameof(Visibility.PublicProperty), names);
    }

    [Fact]
    public void HideHidesPublicMembers()
    {
        Assert.DoesNotContain(nameof(Visibility.Hidden), Names(typeof(Visibility)));
    }

    [Fact]
    public void DerivedHideAttributeHidesPublicMembers()
    {
        Assert.DoesNotContain(nameof(Visibility.Injected), Names(typeof(Visibility)));
    }

    [Fact]
    public void ShowRevealsPrivateMembers()
    {
        var names = Names(typeof(Visibility));

        Assert.Contains("_secret", names);
        Assert.Contains("SecretProperty", names);
    }

    [Fact]
    public void ShowOverridesHide()
    {
        Assert.Contains(nameof(Visibility.Both), Names(typeof(Visibility)));
    }

    [Fact]
    public void PrivateAndGetOnlyMembersWithoutShowAreHidden()
    {
        var names = Names(typeof(Visibility));

        Assert.DoesNotContain("_privateField", names);
        Assert.DoesNotContain(nameof(Visibility.GetOnly), names);
        Assert.DoesNotContain("<PublicProperty>k__BackingField", names);
    }

    [Fact]
    public void PublicReadonlyFieldsAreVisibleAndReadOnly()
    {
        var names = Names(typeof(Visibility));
        var frozen = typeof(Visibility).GetField(nameof(Visibility.Frozen))!;

        Assert.Contains(nameof(Visibility.Frozen), names);
        Assert.True(MemberMetadata.For(frozen).IsReadOnly);
        Assert.DoesNotContain(nameof(Visibility.HiddenFrozen), names);
        Assert.DoesNotContain("_privateFrozen", names);
    }

    [Fact]
    public void ConstantsAreNeverVisible()
    {
        var constant = typeof(Visibility).GetField(nameof(Visibility.Constant))!;

        Assert.False(MemberMetadata.For(constant).IsVisible);
        Assert.True(MemberMetadata.For(constant).IsReadOnly);
    }

    [Fact]
    public void IndexersAndMethodsAreNeverMembers()
    {
        var names = Names(typeof(Visibility));

        Assert.DoesNotContain("Item", names);
        Assert.DoesNotContain(nameof(Visibility.Method), names);
    }

    [Fact]
    public void WriteOnlyAndByRefLikeMembersAreNeverMembers()
    {
        Assert.Equal([nameof(Unsupported.Valid)], Names(typeof(Unsupported)));
    }

    [Fact]
    public void OverriddenMembersKeepBaseAttributes()
    {
        var metadata = FormBuilder.EditableMetadata(typeof(Overridden));

        var ordered = Assert.Single(metadata);
        Assert.Equal(nameof(Overridden.Rank), ordered.Member.Name);
        Assert.Equal(-4, ordered.Priority);
        Assert.NotNull(ordered.GetAttribute<RangeAttribute>());
    }

    [Fact]
    public void SetOrderSortsMembersAndKeepsDeclarationOrderOnTies()
    {
        Assert.Equal(["First", "A", "B", "Last"], Names(typeof(Ordered)));
    }

    [Fact]
    public void EditableMembersMatchesEditableMetadataAndIsCached()
    {
        var members = FormBuilder.EditableMembers(typeof(Ordered));

        Assert.Equal(FormBuilder.EditableMetadata(typeof(Ordered)).Select(static m => m.Member), members);
        Assert.Same(members, FormBuilder.EditableMembers(typeof(Ordered)));
        Assert.Same(FormBuilder.EditableMetadata(typeof(Ordered)), FormBuilder.EditableMetadata(typeof(Ordered)));
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(static () => FormBuilder.Build(null!));
        Assert.Throws<ArgumentNullException>(static () => FormBuilder.Section(null!, "x"));
        Assert.Throws<ArgumentNullException>(static () => FormBuilder.EditableMembers(null!));
        Assert.Throws<ArgumentNullException>(static () => FormBuilder.EditableMetadata(null!));
    }

    [Fact]
    public void BuildTitlesWithTypeNameByDefault()
    {
        var target = new Ordered();
        var model = FormBuilder.Build(target);

        Assert.Same(target, model.Target);
        var section = Assert.Single(model.Sections);
        Assert.Equal(nameof(Ordered), section.Title);
        Assert.Same(target, section.Target);
        Assert.False(section.Removable);
    }

    [Fact]
    public void BuildTitlesWithTitle()
    {
        var model = FormBuilder.Build(new Titled());

        Assert.Equal("Custom Title", Assert.Single(model.Sections).Title);
    }

    [Fact]
    public void SectionSkipsMembersWhoseGetterThrowsWhileBuilding()
    {
        var target = new Throwing { Fail = true };
        var section = FormBuilder.Section(target, "S");

        Assert.DoesNotContain(section.Fields, static field => field.Name == nameof(Throwing.Value));
        Assert.Contains(section.Fields, static field => field.Name == nameof(Throwing.Fail));
    }

    [Fact]
    public void ConditionAttributesResolveFieldsPropertiesAndMethods()
    {
        var target = new ConditionalFields { ShowByField = true, HideByProperty = false, CanEdit = false };
        var section = FormBuilder.Section(target, "S");
        var show = Field(section, nameof(ConditionalFields.Shown));
        var hide = Field(section, nameof(ConditionalFields.Hidden));
        var enable = Field(section, nameof(ConditionalFields.Enabled));
        var disable = Field(section, nameof(ConditionalFields.Disabled));
        var method = Field(section, nameof(ConditionalFields.MethodControlled));
        var privateField = Field(section, nameof(ConditionalFields.ShownByPrivateField));

        Assert.True(show.IsVisible);
        Assert.True(hide.IsVisible);
        Assert.True(enable.IsReadOnly);
        Assert.False(disable.IsReadOnly);
        Assert.True(method.IsVisible);
        Assert.True(privateField.IsVisible);

        target.ShowByField = false;
        target.HideByProperty = true;
        target.CanEdit = true;
        Assert.False(show.IsVisible);
        Assert.False(hide.IsVisible);
        Assert.False(enable.IsReadOnly);
        Assert.True(disable.IsReadOnly);
        Assert.False(method.IsVisible);
    }

    [Fact]
    public void InvalidConditionReferenceReportsFailureAndFailsClosed()
    {
        var target = new ConditionalFields();
        var failures = new List<FormFailure>();
        var section = FormBuilder.Section(target, "S", new FormOptions { FailureReporter = failures.Add });
        var field = Field(section, nameof(ConditionalFields.InvalidCondition));

        Assert.False(field.IsVisible);
        var failure = Assert.Single(failures, static failure => failure.Member == nameof(ConditionalFields.InvalidCondition));
        Assert.Equal(FormFailureKind.Condition, failure.Kind);
        Assert.Equal(nameof(ConditionalFields.InvalidCondition), failure.Member);
        Assert.Contains("MissingCondition", failure.Exception.Message);
    }

    [Fact]
    public void ConditionMethodFailureIsReportedAndFailsClosed()
    {
        var target = new ConditionalFields { ThrowFromCondition = true };
        var failures = new List<FormFailure>();
        var section = FormBuilder.Section(target, "S", new FormOptions { FailureReporter = failures.Add });
        var field = Field(section, nameof(ConditionalFields.ThrowingCondition));

        Assert.False(field.IsVisible);
        var failure = Assert.Single(failures, static failure => failure.Member == nameof(ConditionalFields.ThrowingCondition));
        Assert.Equal(FormFailureKind.Condition, failure.Kind);
        Assert.IsType<InvalidOperationException>(failure.Exception);
    }

    [Fact]
    public void ConditionAttributesRemainConsistentAcrossSelectionAndRenderPasses()
    {
        var target = new ConditionalFields { ShowByField = true, CanEdit = true };
        var field = Field(FormBuilder.Section(target, "S"), nameof(ConditionalFields.Shown));
        var context = new FormRenderContext();

        Assert.True(context.IsVisible("shown", field, Pass.Pass1Build));
        target.ShowByField = false;
        Assert.True(context.IsVisible("shown", field, Pass.Pass2Render));
        Assert.False(context.IsVisible("shown", field, Pass.Pass1Build));
    }

    [Fact]
    public void AttributeConditionsRequireEverySelectedOwnerToPass()
    {
        var first = new ConditionalFields { ShowByField = true };
        var second = new ConditionalFields { ShowByField = false };
        var firstField = Field(FormBuilder.Section(first, "First"), nameof(ConditionalFields.Shown));
        var secondField = Field(FormBuilder.Section(second, "Second"), nameof(ConditionalFields.Shown));
        var shared = FormField.Combine([firstField, secondField]);

        Assert.False(shared.IsVisible);
        second.ShowByField = true;
        Assert.True(shared.IsVisible);
    }

    [Fact]
    public void SectionKeepsTitleAndRemovable()
    {
        var section = FormBuilder.Section(new Ordered(), "Heading", removable: true);

        Assert.Equal("Heading", section.Title);
        Assert.True(section.Removable);
        Assert.Equal(4, section.Fields.Count);
    }

    [Fact]
    public void ButtonsIncludeParameterlessAndTypedParameterActions()
    {
        var section = FormBuilder.Section(new Actions(), "S");

        var button = Assert.Single(section.Buttons, static button => button.Label == "Reset To Defaults");
        Assert.Equal("Reset To Defaults", button.Label);
        Assert.True(button.IsEnabled);
    }

    [Fact]
    public void ParameterButtonEditsTypedArgumentsAndInvokesOnce()
    {
        var target = new Actions();
        var notified = new List<object>();
        var section = FormBuilder.Section(target, "S", new FormOptions { MutationNotifier = notified.Add });
        var button = Assert.Single(section.Buttons, static button => button.Label == "Apply Count");

        Assert.Equal(typeof(int), Assert.Single(button.Arguments).ValueType);
        Assert.Equal("✓", button.Icon);
        Assert.Equal(ButtonSize.Small, button.Size);
        Assert.True(button.Arguments[0].SetValue(42));
        button.Invoke();

        Assert.Equal(42, target.Resets);
        Assert.Equal([target], notified);
    }

    [Fact]
    public void LayoutIncludesButtonGroupsAndKeepsActionArgumentsAcrossBuilds()
    {
        var target = new Actions();
        var first = FormBuilder.Section(target, "S");
        var actionGroup = Assert.Single(first.Layout, item => item.Group?.Kind == FormGroupKind.Button).Group!;
        var action = Assert.Single(actionGroup.Items, item => item.Button is not null).Button!;
        Assert.True(action.Arguments[0].SetValue(73));

        var next = FormBuilder.Section(target, "S");
        var rebuiltGroup = Assert.Single(next.Layout, item => item.Group?.Kind == FormGroupKind.Button).Group!;
        var rebuilt = Assert.Single(rebuiltGroup.Items, item => item.Button?.Identity == action.Identity).Button!;
        Assert.Equal(73, rebuilt.Arguments[0].GetValue());
    }

    [Fact]
    public void ButtonInvokesMethodAndNotifiesOnce()
    {
        var target = new Actions();
        var notified = new List<object>();
        var section = FormBuilder.Section(target, "S", new FormOptions { MutationNotifier = notified.Add });

        section.Buttons[0].Invoke();

        Assert.Equal(1, target.Resets);
        Assert.Equal([target], notified);
    }

    [Fact]
    public void ThrowingButtonReportsActionFailureWithoutNotifying()
    {
        var target = new Actions { Fail = true };
        var notified = new List<object>();
        var failures = new List<FormFailure>();
        var options = new FormOptions { MutationNotifier = notified.Add, FailureReporter = failures.Add };

        FormBuilder.Section(target, "S", options).Buttons[0].Invoke();

        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Action, failure.Kind);
        Assert.Same(target, failure.Target);
        Assert.Equal(nameof(Actions.ResetToDefaults), failure.Member);
        Assert.IsType<InvalidOperationException>(failure.Exception);
        Assert.Empty(notified);
    }

    [Fact]
    public void ThrowingButtonWithoutReporterIsSwallowed()
    {
        var section = FormBuilder.Section(new Actions { Fail = true }, "S");

        section.Buttons[0].Invoke();
    }

    [Fact]
    public void ReadOnlyFormHasNoButtons()
    {
        var section = FormBuilder.Section(new Actions(), "S", new FormOptions { ReadOnly = true });

        Assert.Empty(section.Buttons);
    }

    [Fact]
    public void ButtonChecksLiveReadOnlyConditionBeforeInvoking()
    {
        var target = new Actions();
        var locked = false;
        var button = FormBuilder.Section(target, "S", new FormOptions { ReadOnlyCondition = () => locked }).Buttons[0];
        button.Invoke();
        locked = true;
        button.Invoke();
        Assert.Equal(1, target.Resets);
    }

    [Fact]
    public void ButtonHonoursCanInvoke()
    {
        Assert.False(new Button("B", static () => { }, static () => false).IsEnabled);
        Assert.True(new Button("B", static () => { }, static () => true).IsEnabled);
    }

    [Fact]
    public void EnabledFieldIsExcludedFromBodyFields()
    {
        var section = FormBuilder.Section(new Ordered(), "S");
        var enabled = section.Fields[1];

        var withSwitch = section with { EnabledField = enabled };

        Assert.Same(section.Fields, section.BodyFields);
        Assert.Equal(3, withSwitch.BodyFields.Count);
        Assert.DoesNotContain(enabled, withSwitch.BodyFields);
        Assert.Equal(4, withSwitch.Fields.Count);
    }

    [Fact]
    public void FormModelEmptyHasNoSections()
    {
        Assert.Empty(FormModel.Empty.Sections);
        Assert.NotNull(FormModel.Empty.Target);
    }

    [Fact]
    public void FormInspectionCarriesConsumerIdentity()
    {
        var target = new Ordered();
        var inspection = new FormInspection(target, FormBuilder.Build(target), "key");

        Assert.Equal("key", inspection.Key);
        Assert.Null(inspection.Context);
        Assert.Same(target, inspection.Model.Target);
    }

    static List<string> Names(Type type) => [.. FormBuilder.EditableMembers(type).Select(static member => member.Name)];

    static FormField Field(FormSection section, string name) =>
        section.Fields.Single(field => field.Name == name);

    sealed class InjectedAttribute : HideAttribute;

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Visibility
    {
        public int PublicField = 1;
        public int PublicProperty { get; set; }
        [Hide] public int Hidden { get; set; }
        [Injected] public int Injected { get; set; }
        [Show, Hide] public int Both { get; set; }
        public int GetOnly => 1;
        public readonly int Frozen = 1;
        [Hide] public readonly int HiddenFrozen = 1;
        readonly int _privateFrozen = 1;
        [Show] public const int Constant = 1;
        [Show] int _secret;
        readonly int _privateField = 1;
        [Show] int SecretProperty { get; set; }

        public int this[int index] => index;

        public void Method() => _secret = _privateField + SecretProperty + _privateFrozen;
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Ordered
    {
        public int A { get; set; }
        [SetOrder(10)] public int Last { get; set; }
        public int B { get; set; }
        [SetOrder(-1)] public int First { get; set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Unsupported
    {
        public int Valid { get; set; }
        [Show] public int WriteOnly { set => Valid = value; }
        public Span<int> Span { get => []; set => _ = value; }
    }

    class Inherited
    {
        [Range(2, 3), SetOrder(-4)] public virtual int Rank { get; set; }
        [Hide] public virtual int Hidden { get; set; }
    }

    sealed class Overridden : Inherited
    {
        public override int Rank { get; set; }
        public override int Hidden { get; set; }
    }

    sealed class Titled : ITitled
    {
        public string Title => "Custom Title";
    }

    sealed class Throwing
    {
        public bool Fail { get; set; }
        public int Value
        {
            get => Fail ? throw new InvalidOperationException() : 1;
            set => _ = value;
        }
    }

    sealed class ConditionalFields
    {
        public bool ShowByField;
        public bool HideByProperty { get; set; }
        public bool CanEdit { get; set; }
        public bool ThrowFromCondition { get; set; }

        [ShowIf(nameof(ShowByField))] public int Shown { get; set; }
        readonly bool _privateCondition = true;
        [ShowIf(nameof(_privateCondition))] public int ShownByPrivateField { get; set; }
        [HideIf(nameof(HideByProperty))] public int Hidden { get; set; }
        [EnableIf(nameof(CanEdit))] public int Enabled { get; set; }
        [DisableIf(nameof(CanEdit))] public int Disabled { get; set; }
        [ShowIf(nameof(ShouldShowMethod))] public int MethodControlled { get; set; }
        [ShowIf("MissingCondition")] public int InvalidCondition { get; set; }
        [ShowIf(nameof(ThrowingMethod))] public int ThrowingCondition { get; set; }

        public bool ShouldShowMethod() => !CanEdit;
        public bool ReadPrivateCondition() => _privateCondition;

        public bool ThrowingMethod() => ThrowFromCondition
            ? throw new InvalidOperationException("Condition failure")
            : true;
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Actions
    {
        public bool Fail;
        public int Resets;

        [Button]
        public void ResetToDefaults()
        {
            if (Fail)
            {
                throw new InvalidOperationException();
            }

            Resets++;
        }

        [Button] public void WithArgument(int value) => Resets = value;

        [Button("Apply Count", Icon = "✓", Size = ButtonSize.Small), ButtonGroup("Actions")]
        public void SetCount(int value) => Resets = value;

        public void NotAButton() => Resets = 0;
    }
}
