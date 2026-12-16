using Autoformers;
using Guinevere.Tests.Controls;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>Verifies typed option providers and inline type policies.</summary>
public sealed class ValueDropdownTests
{
    sealed class Model
    {
        public IReadOnlyList<ValueOption<int>> Options { get; set; } =
            [new("One", 1), new("Five", 5)];
        public int ProviderCalls { get; private set; }
        public int ChangedCalls { get; private set; }

        [ValueDropdown(nameof(GetOptions)), OnValueChanged(nameof(OnChanged))]
        public int Selected { get; set; } = 99;

        public IEnumerable<ValueOption<int>> GetOptions()
        {
            ProviderCalls++;
            return Options;
        }

        public void OnChanged() => ChangedCalls++;
    }

    class RuleModel
    {
        public int Selected { get; set; }
        public virtual IReadOnlyList<ValueOption<int>> Options { get; set; } = [new("Shared", 2), new("Local", 3)];
    }

    sealed class FailingRuleModel : RuleModel
    {
        public override IReadOnlyList<ValueOption<int>> Options => throw new InvalidOperationException("options failed");
    }

    sealed class UnrelatedRuleModel
    {
        public int Selected { get; set; }
    }

    sealed class BrokenDropdownModel
    {
        [ValueDropdown(nameof(ThrowingOptions))] public int Selected { get; set; }
        public IEnumerable<ValueOption<int>> ThrowingOptions() => throw new InvalidOperationException("provider failed");
    }

    sealed class InvalidDropdownModel
    {
        [ValueDropdown(nameof(Options))] public int Selected { get; set; }
        public IEnumerable<ValueOption<string>> Options() => [new("Wrong type", "x")];
    }

    sealed class MissingDropdownModel
    {
        [ValueDropdown("NoSuchOptions")] public int Selected { get; set; }
    }

    sealed class Child : INode
    {
        public int Count { get; set; }
    }

    sealed class OtherNode : INode
    {
        public int Count { get; set; }
    }

    interface INode { }

    sealed class Owner
    {
        [InlineEditor(false)] public Child Hidden { get; set; } = new();
        [TypeFilter(typeof(Child))] public INode Limited { get; set; } = new Child();
        [TypeFilter(typeof(Child))] public INode Filtered { get; set; } = new OtherNode();
        public Child Child { get; set; } = new();
    }

    /// <summary>Named providers resolve once per frame build and apply one typed write with one callback.</summary>
    [Fact]
    public void NamedProviderRefreshesAndWritesTypedValueOnce()
    {
        using var harness = new FrameHarness(600, 500);
        var model = new Model();
        var notifications = 0;
        var field = FormField.ForMember(typeof(Model).GetProperty(nameof(Model.Selected))!, model,
            new FormOptions { MutationNotifier = _ => notifications++ });
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.FormField(field, "selected", context);

        harness.Frame(Draw);
        Assert.Equal(1, model.ProviderCalls);
        Assert.NotNull(EnumDropdownTests.Find(harness, "/value/button"));

        EnumDropdownTests.Click(harness, Draw, "/value/button");
        EnumDropdownTests.Click(harness, Draw, "/value/list/1");

        Assert.Equal(5, model.Selected);
        Assert.Equal(1, model.ChangedCalls);
        Assert.Equal(1, notifications);

        model.Options = [new("Updated", 7), new("Eight", 8)];
        model.Selected = 7;
        harness.Frame(Draw);
        Assert.True(model.ProviderCalls >= 4);
        EnumDropdownTests.Click(harness, Draw, "/value/button");
        EnumDropdownTests.Click(harness, Draw, "/value/list/1");

        Assert.Equal(8, model.Selected);
        Assert.Equal(2, model.ChangedCalls);
        Assert.Equal(2, notifications);

        model.Options = [];
        model.Selected = 123;
        harness.Frame(Draw);
        Assert.NotNull(EnumDropdownTests.Find(harness, "/value/button"));
    }

    /// <summary>Named provider delegates are reused for repeated builds of the same owner type.</summary>
    [Fact]
    public void NamedProviderBindingIsCachedByOwnerAndValueType()
    {
        Assert.True(ValueDropdownResolver.TryBind(typeof(Model), typeof(int), nameof(Model.GetOptions),
            out var first, out var firstFailure));
        Assert.True(ValueDropdownResolver.TryBind(typeof(Model), typeof(int), nameof(Model.GetOptions),
            out var second, out var secondFailure));

        Assert.Null(firstFailure);
        Assert.Null(secondFailure);
        Assert.Same(first, second);
    }

    [Fact]
    public void TypedProviderRejectsNullDelegatesAndMismatchedFieldTypes()
    {
        var model = new Model();
        var field = FormField.ForMember(typeof(Model).GetProperty(nameof(Model.Selected))!, model);
        var display = FormField.Display("Count", model, static () => 1);

        Assert.Throws<ArgumentNullException>(() => field.ValueDropdown<Model, int>(null!));
        Assert.Throws<ArgumentException>(() => display.ValueDropdown<Model, string>(
            static _ => [new ValueOption<string>("One", "1")]));
    }

    /// <summary>Invalid provider declarations report a read failure and expose no choices.</summary>
    [Fact]
    public void InvalidNamedProviderFailsClosedAndReportsBindingFailure()
    {
        var failures = new List<FormFailure>();
        var target = new InvalidDropdownModel();
        var field = FormField.ForMember(typeof(InvalidDropdownModel).GetProperty(nameof(target.Selected))!, target,
            new FormOptions { FailureReporter = failures.Add });

        Assert.True(field.HasValueDropdown);
        Assert.Empty(field.ValueOptions());
        Assert.Equal(FormFailureKind.Read, Assert.Single(failures).Kind);
        Assert.Equal(nameof(InvalidDropdownModel.Options), failures[0].Member);
    }

    /// <summary>Calculated fields have no dropdown choices until a provider is explicitly attached.</summary>
    [Fact]
    public void CalculatedFieldWithoutSourcesHasNoDropdownOptions()
    {
        var field = FormField.Display("Count", new Model(), static () => 3);

        Assert.False(field.HasValueDropdown);
        Assert.Empty(field.ValueOptions());

        field.ValueDropdown<Model, int>(static owner => owner.Options);
        Assert.True(field.HasValueDropdown);
        Assert.Empty(field.ValueOptions());
    }

    [Fact]
    public void CombinedNamedDropdownUsesSharedSourceOptionsAndHonorsReadOnlyState()
    {
        var first = new Model { Options = [new("Shared", 2), new("First", 4)] };
        var second = new Model { Options = [new("Shared label", 2), new("Second", 5)] };
        var property = typeof(Model).GetProperty(nameof(Model.Selected))!;
        var combined = FormField.Combine([FormField.ForMember(property, first), FormField.ForMember(property, second)]);

        Assert.Equal([new FormValueOption("Shared", 2)], combined.ValueOptions());

        var readOnly = FormField.ForMember(property, first, new FormOptions { ReadOnly = true });
        Assert.Empty(readOnly.ValueOptions());

        var unbound = new FormField("element", typeof(int), first, static () => 1, static _ => true, null,
            isReadOnly: false);
        Assert.Empty(unbound.ValueOptions());
    }

    /// <summary>Throwing and missing named providers report errors instead of escaping render.</summary>
    [Fact]
    public void ThrowingAndAmbiguousNamedProvidersReportReadFailures()
    {
        var failures = new List<FormFailure>();
        var options = new FormOptions { FailureReporter = failures.Add };
        var throwing = new BrokenDropdownModel();
        var brokenField = FormField.ForMember(typeof(BrokenDropdownModel).GetProperty(nameof(throwing.Selected))!,
            throwing, options);
        Assert.Empty(brokenField.ValueOptions());

        var missing = new MissingDropdownModel();
        var missingField = FormField.ForMember(typeof(MissingDropdownModel).GetProperty(nameof(missing.Selected))!,
            missing, options);
        Assert.Empty(missingField.ValueOptions());

        Assert.Equal(2, failures.Count);
        Assert.All(failures, static failure => Assert.Equal(FormFailureKind.Read, failure.Kind));
        Assert.Contains(failures, static failure => failure.Exception is InvalidOperationException
        { Message: "provider failed" });
        Assert.Contains(failures, static failure => failure.Exception is MissingMemberException);
    }

    /// <summary>Fluent providers remain typed, and mixed fields offer a shared choice without a fake value.</summary>
    [Fact]
    public void TypedFluentProviderSupportsMixedFields()
    {
        using var harness = new FrameHarness(600, 500);
        var first = new Model { Selected = 1 };
        var second = new Model { Selected = 5 };
        var field = FormField.Combine([
            FormField.ForMember(typeof(Model).GetProperty(nameof(Model.Selected))!, first),
            FormField.ForMember(typeof(Model).GetProperty(nameof(Model.Selected))!, second),
        ]).ValueDropdown<Model, int>(static owner => owner.Options);
        void Draw(Gui gui) => gui.FormField(field, "mixed");

        harness.Frame(Draw);
        EnumDropdownTests.Click(harness, Draw, "/value/button");
        EnumDropdownTests.Click(harness, Draw, "/value/list/1");

        Assert.Equal(5, first.Selected);
        Assert.Equal(5, second.Selected);
        Assert.False(field.HasMixedValue);
    }

    /// <summary>Typed member rules expose choices supported by every selected owner.</summary>
    [Fact]
    public void RuleBuilderDropdownIntersectsOwnerOptions()
    {
        var first = new RuleModel { Selected = 1, Options = [new("Shared", 2), new("First", 4)] };
        var second = new RuleModel { Selected = 3, Options = [new("Shared too", 2), new("Second", 5)] };
        var options = new FormOptions();
        var field = FormField.Combine([
            FormField.ForMember(typeof(RuleModel).GetProperty(nameof(RuleModel.Selected))!, first, options),
            FormField.ForMember(typeof(RuleModel).GetProperty(nameof(RuleModel.Selected))!, second, options)
        ]);

        field.ValueDropdown<RuleModel, int>(static owner => owner.Options);

        Assert.Equal([new FormValueOption("Shared", 2)], field.ValueOptions());
        Assert.True(field.HasMixedValue);

        var ruled = Assert.Single(FormBuilder.Build(first, static rules => rules.For(static owner => owner.Selected)
            .ValueDropdown(static owner => owner.Options), options).Sections).Fields
            .Single(static candidate => candidate.Name == nameof(RuleModel.Selected));
        Assert.Equal(first.Options.Select(static option => new FormValueOption(option.Label, option.Value)),
            ruled.ValueOptions());
    }

    /// <summary>A failed typed provider reports its owner and yields no unsafe choices.</summary>
    [Fact]
    public void TypedProviderFailureReportsAndFailsClosed()
    {
        var failures = new List<FormFailure>();
        var first = new RuleModel();
        var second = new FailingRuleModel();
        var options = new FormOptions { FailureReporter = failures.Add };
        var field = FormField.Combine([
            FormField.ForMember(typeof(RuleModel).GetProperty(nameof(RuleModel.Selected))!, first, options),
            FormField.ForMember(typeof(RuleModel).GetProperty(nameof(RuleModel.Selected))!, second, options)
        ]).ValueDropdown<RuleModel, int>(static owner => owner.Options);

        Assert.Empty(field.ValueOptions());
        Assert.Equal(FormFailureKind.Read, Assert.Single(failures).Kind);
        Assert.Same(second, failures[0].Target);
    }

    /// <summary>A typed provider rejects selected owners of an incompatible type and reports the failed read.</summary>
    [Fact]
    public void TypedProviderRejectsIncompatibleOwnerAndFailsClosed()
    {
        var failures = new List<FormFailure>();
        var owner = new RuleModel();
        var other = new UnrelatedRuleModel();
        var options = new FormOptions { FailureReporter = failures.Add };
        var field = FormField.Combine([
            FormField.ForMember(typeof(RuleModel).GetProperty(nameof(RuleModel.Selected))!, owner, options),
            FormField.ForMember(typeof(UnrelatedRuleModel).GetProperty(nameof(UnrelatedRuleModel.Selected))!, other,
                options),
        ]).ValueDropdown<RuleModel, int>(static current => current.Options);

        Assert.Empty(field.ValueOptions());
        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Read, failure.Kind);
        Assert.Same(other, failure.Target);
        Assert.IsType<InvalidOperationException>(failure.Exception);
    }

    /// <summary>Inline attributes gate nested rendering while ordinary nested objects still render.</summary>
    [Fact]
    public void InlineEditorAndTypeFilterControlNestedForms()
    {
        using var harness = new FrameHarness(600, 500);
        var owner = new Owner();
        var model = FormBuilder.Build(owner);
        void Draw(Gui gui) => gui.Form(model, "owner", new FormRenderContext());

        harness.Frame(Draw);

        var fields = model.Sections[0].BodyFields;
        Assert.Null(EnumDropdownTests.Find(harness, $"/f{FieldIndex(nameof(Owner.Hidden))}/body"));
        Assert.NotNull(EnumDropdownTests.Find(harness, $"/f{FieldIndex(nameof(Owner.Limited))}/body"));
        Assert.Null(EnumDropdownTests.Find(harness, $"/f{FieldIndex(nameof(Owner.Filtered))}/body"));
        Assert.NotNull(EnumDropdownTests.Find(harness, $"/f{FieldIndex(nameof(Owner.Child))}/body"));

        int FieldIndex(string name) => fields.Select((field, index) => (field, index))
            .Single(entry => entry.field.Name == name).index;
    }
}
