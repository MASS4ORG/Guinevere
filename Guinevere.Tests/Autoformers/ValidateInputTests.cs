using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public sealed class ValidateInputTests
{
    [Fact]
    public void InvalidValuesShowFeedbackAndRemainEditable()
    {
        var target = new Model { Port = 0 };
        var field = Field(target, nameof(Model.Port));
        var gui = Render(new FormRenderContext(), field);

        Assert.NotNull(Find(gui, "field/validate-input/error/0"));
        Assert.True(field.SetValue(8080));
        Assert.Equal(8080, target.Port);
        Assert.Empty(field.ValidationMessages());
    }

    [Fact]
    public void ValidationRunsForEachOwnerOfACombinedField()
    {
        var invalid = Field(new Model { Port = 0 }, nameof(Model.Port));
        var valid = Field(new Model { Port = 443 }, nameof(Model.Port));
        var field = FormField.Combine([invalid, valid]);

        Assert.Equal(["Port must be between 1 and 65535."], field.ValidationMessages());
        Assert.True(field.SetValue(80));
        Assert.All(field.Sources, static source => Assert.Empty(source.ValidationMessages()));
    }

    [Fact]
    public void ValidationSnapshotKeepsPassesConsistent()
    {
        var target = new Model { Port = 0 };
        var field = Field(target, nameof(Model.Port));
        var context = new FormRenderContext();

        Assert.Equal(["Port must be between 1 and 65535."],
            [.. context.ValidationResults("field", field, Pass.Pass1Build).Select(static result => result.Message)]);
        target.Port = 10;

        Assert.Equal(["Port must be between 1 and 65535."],
            [.. context.ValidationResults("field", field, Pass.Pass2Render).Select(static result => result.Message)]);
    }

    [Fact]
    public void ValidationSnapshotRetainsSeverityForTheRenderer()
    {
        var target = new Model { Port = 0 };
        var field = FormBuilder.Build(target, static rules => rules.For(static owner => owner.Port)
            .Validate(static (_, port) => port > 0, "Port must be positive.", ValidationSeverity.Warning))
            .Sections.Single().Fields.Single();
        var context = new FormRenderContext();

        var result = Assert.Single(context.ValidationResults("field", field, Pass.Pass1Build),
            static value => value.Validator == "typed rule");

        Assert.Equal(ValidationSeverity.Warning, result.Severity);
        Assert.Equal(ValidationSeverity.Warning,
            Assert.Single(context.ValidationResults("field", field, Pass.Pass2Render),
                static value => value.Validator == "typed rule").Severity);
        var gui = Render(context, field);
        Assert.NotNull(Find(gui, "field/validate-input/error/0"));
    }

    [Fact]
    public void TypedValidationWithoutAnAttributeIsRendered()
    {
        var field = FormBuilder.Build(new PlainModel(), static rules => rules.For(static owner => owner.Value)
            .Validate(static (_, value) => value > 0, "Value must be positive.", ValidationSeverity.Warning))
            .Sections.Single().Fields.Single();

        var gui = Render(new FormRenderContext(), field);

        Assert.NotNull(Find(gui, "field/validate-input/error/0"));
    }

    [Fact]
    public void RequiredFeedbackUsesTheSamePassSnapshotAsHeadlessValidation()
    {
        var target = new RequiredModel { Value = " " };
        var field = Field(target, nameof(RequiredModel.Value));
        var context = new FormRenderContext();

        Assert.Single(field.Validate());
        Assert.True(context.RequiredMissing("field", field, Pass.Pass1Build));
        target.Value = "valid";
        Assert.True(context.RequiredMissing("field", field, Pass.Pass2Render));
    }

    [Fact]
    public void ValidatorNamedRequiredIsNotConfusedWithTheRequiredAttribute()
    {
        var field = Field(new NamedRequiredModel(), nameof(NamedRequiredModel.Value));
        var context = new FormRenderContext();

        Assert.Single(context.ValidationResults("field", field, Pass.Pass1Build));
        Assert.False(context.RequiredMissing("field", field, Pass.Pass1Build));
    }

    [Fact]
    public void NamedBooleanFieldsAndPropertiesValidateLiveValues()
    {
        var target = new BooleanValidators();
        var byField = Field(target, nameof(BooleanValidators.FieldValue));
        var byProperty = Field(target, nameof(BooleanValidators.PropertyValue));

        Assert.Single(byField.Validate());
        Assert.Single(byProperty.Validate());
        target.FieldValid = true;
        target.PropertyValid = true;
        Assert.Empty(byField.Validate());
        Assert.Empty(byProperty.Validate());
    }

    [Fact]
    public void ValidatorReceivesNullableFieldValueIncludingNull()
    {
        var target = new NullableModel { Value = null };
        var field = Field(target, nameof(NullableModel.Value));

        Assert.Equal(["Value must be positive."], field.ValidationMessages());
        Assert.True(field.SetValue(4));
        Assert.Empty(field.ValidationMessages());
    }

    [Fact]
    public void MultipleAttributesRenderEachMessageOnceWithUniqueIds()
    {
        var field = Field(new MultipleModel(), nameof(MultipleModel.Value));
        Assert.Equal(2, field.ValidationMessages().Count);
        Assert.Equal(2, new FormRenderContext().ValidationResults("field", field, Pass.Pass1Build).Count);
        var gui = Render(new FormRenderContext(), field);
        var nodes = Walk(gui.RootNode!).ToArray();

        Assert.Single(nodes, static node => node.Id == "field/validate-input");
        Assert.Single(nodes, static node => node.Id == "field/validate-input/error/0");
        Assert.Single(nodes, static node => node.Id == "field/validate-input/error/1");
        Assert.Equal(nodes.Length, nodes.Select(static node => node.Id).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void MissingValidatorsAndThrownValidatorsUseFailurePolicy()
    {
        List<FormFailure> failures = [];
        var target = new FailureModel();
        var options = new FormOptions { FailureReporter = failures.Add };
        var missing = Field(target, nameof(FailureModel.Missing), options);
        var throwing = Field(target, nameof(FailureModel.Value), options);

        Assert.Contains(failures, static failure => failure.Kind == FormFailureKind.Validation
            && failure.Exception.Message.Contains("MustExist", StringComparison.Ordinal));
        Assert.Contains(throwing.ValidationMessages(), static message => message.Contains("Validation failed", StringComparison.Ordinal));
        Assert.Contains(missing.ValidationMessages(), static message => message.Contains("Validation unavailable", StringComparison.Ordinal));
        Assert.Contains(failures, static failure => failure.Kind == FormFailureKind.Validation
            && failure.Exception.Message == "validator failed");
        Assert.True(missing.SetValue("still editable"));
    }

    [Fact]
    public void IncompatibleValidatorSignaturesUseFailurePolicy()
    {
        List<FormFailure> failures = [];
        var field = Field(new InvalidSignatureModel(), nameof(InvalidSignatureModel.Value),
            new FormOptions { FailureReporter = failures.Add });

        Assert.Contains(field.ValidationMessages(), static message => message.Contains("Validation unavailable", StringComparison.Ordinal));
        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Validation, failure.Kind);
        Assert.Contains("must name a bool field", failure.Exception.Message);
    }

    [Fact]
    public void HiddenFieldDoesNotRunItsValidator()
    {
        var target = new HiddenModel();
        var field = Field(target, nameof(HiddenModel.Value));
        var context = new FormRenderContext();

        Assert.False(context.IsVisible("hidden", field, Pass.Pass1Build));
        Assert.Empty(context.ValidationResults("hidden", field, Pass.Pass1Build));
        Assert.Equal(0, target.ValidatorCalls);
    }

    [Fact]
    public void FeedbackIsLocalizedAndDrawerIsRegistered()
    {
        var context = new FormRenderContext { Translate = static message => $"translated:{message}" };

        Assert.Equal("translated:bad input", ValidateInputDrawer.Message("bad input", context));
        Assert.Same(ValidateInputDrawer.Instance,
            FormDrawers.Default.AttributeDrawer(typeof(ValidateInputAttribute)));
    }

    [Theory]
    [InlineData(ValidationSeverity.Information, "info")]
    [InlineData(ValidationSeverity.Warning, "warning")]
    [InlineData(ValidationSeverity.Error, "negative")]
    public void ValidationSeveritySelectsItsPresentationToken(ValidationSeverity severity, string token)
    {
        var gui = new Gui();

        Assert.Equal(ExcaliburStyles.TokenColor(gui, token), ValidateInputDrawer.SeverityColor(gui, severity));
    }

    static Gui Render(FormRenderContext context, FormField field)
    {
        using var harness = new FrameHarness(800, 500);
        void Draw(Gui gui)
        {
            using (gui.Node(-1, -1, "root").ExpandWidth().Direction(Axis.Vertical).Enter())
            {
                gui.FormField(field, "field", context);
            }
        }

        harness.Frame(Draw);
        return harness.Gui;
    }

    static FormField Field(object target, string name, FormOptions? options = null) =>
        FormField.ForMember(target.GetType().GetMember(name)[0], target, options);

    static LayoutNode? Find(Gui gui, string id) => Walk(gui.RootNode!).FirstOrDefault(node => node.Id == id);

    static IEnumerable<LayoutNode> Walk(LayoutNode node) => node.Children.SelectMany(Walk).Prepend(node);

    sealed class Model
    {
        [ValidateInput(nameof(PortIsValid), "Port must be between 1 and 65535.")]
        public int Port { get; set; }

        bool PortIsValid(int port) => port is > 0 and <= 65535;
    }

    sealed class PlainModel
    {
        public int Value { get; set; }
    }

    sealed class RequiredModel
    {
        [Required] public string Value { get; set; } = "";
    }

    sealed class NamedRequiredModel
    {
        [ValidateInput(nameof(Required))] public int Value { get; set; }
        bool Required() => false;
    }

    sealed class BooleanValidators
    {
        public bool FieldValid;
        public bool PropertyValid { get; set; }
        [ValidateInput(nameof(FieldValid))] public int FieldValue { get; set; }
        [ValidateInput(nameof(PropertyValid))] public int PropertyValue { get; set; }
    }

    sealed class NullableModel
    {
        [ValidateInput(nameof(IsPositive), "Value must be positive.")]
        public int? Value { get; set; }

        bool IsPositive(int? value) => value is > 0;
    }

    sealed class InvalidSignatureModel
    {
        [ValidateInput(nameof(HasInvalidSignature))]
        public string Value { get; set; } = "x";

        bool HasInvalidSignature(int value, string other) => value > 0 && other.Length > 0;
    }

    sealed class MultipleModel
    {
        [ValidateInput(nameof(First), "First error")]
        [ValidateInput(nameof(Second), "Second error")]
        public int Value { get; set; }

        bool First(int value) => false;
        bool Second(int value) => false;
    }

    sealed class HiddenModel
    {
        [HideIf(nameof(IsHidden))]
        [ValidateInput(nameof(Validate))]
        public int Value { get; set; }

        public int ValidatorCalls { get; private set; }
        bool IsHidden() => true;
        bool Validate(int value)
        {
            ValidatorCalls++;
            return false;
        }
    }

    sealed class FailureModel
    {
        [ValidateInput("MustExist")] public string Missing { get; set; } = "x";
        [ValidateInput(nameof(ThrowsValidator), "Failure")]
        public string Value { get; set; } = "x";

        bool ThrowsValidator(string value) => throw new InvalidOperationException("validator failed");
    }
}
