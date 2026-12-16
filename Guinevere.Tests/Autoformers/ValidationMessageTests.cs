using Autoformers;
using Guinevere.Tests.Mocks;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public sealed class ValidationMessageTests
{
    [Fact]
    public void ValidateInputDefaultsToErrorAndCarriesItsMessageType()
    {
        var target = new Model();

        Assert.Equal(ValidationSeverity.Error, Assert.Single(Field(target, nameof(Model.Plain)).Validate()).Severity);
        Assert.Equal(ValidationSeverity.Warning,
            Assert.Single(Field(target, nameof(Model.Warned)).Validate()).Severity);
        Assert.Equal(ValidationSeverity.Information,
            Assert.Single(Field(target, nameof(Model.Informed)).Validate()).Severity);
        Assert.Equal(InfoBoxType.Error, new ValidateInputAttribute("x").MessageType);
    }

    [Fact]
    public void ValidatorMethodMaySetTheMessageAndSeverity()
    {
        var target = new Model { Dynamic = -1 };
        var field = Field(target, nameof(Model.Dynamic));

        var result = Assert.Single(field.Validate());
        Assert.Equal("-1 is negative", result.Message);
        Assert.Equal(ValidationSeverity.Error, result.Severity);

        target.Dynamic = 0;
        result = Assert.Single(field.Validate());
        Assert.Equal("zero is suspicious", result.Message);
        Assert.Equal(ValidationSeverity.Warning, result.Severity);

        target.Dynamic = 1;
        Assert.Empty(field.Validate());
    }

    [Fact]
    public void MessageOnlyMethodKeepsTheAttributeSeverityAndSeesTheDefaultMessage()
    {
        var field = Field(new Model(), nameof(Model.MessageOnly));

        var result = Assert.Single(field.Validate());

        Assert.Equal("fallback!", result.Message);
        Assert.Equal(ValidationSeverity.Information, result.Severity);
    }

    [Fact]
    public void DefaultMessageResolvesAMemberReference()
    {
        var target = new Model { Title = "From member" };
        var field = Field(target, nameof(Model.Referenced));

        Assert.Equal("From member", Assert.Single(field.Validate()).Message);
        target.Title = "Changed";
        Assert.Equal("Changed", Assert.Single(field.Validate()).Message);
    }

    [Fact]
    public void ChildEditsAreSeenByTheParentValidatorBecauseFormsRevalidateLive()
    {
        var target = new Model();
        var field = Field(target, nameof(Model.Parent));
        var attribute = typeof(Model).GetProperty(nameof(Model.Parent))!.GetCustomAttributes(
            typeof(ValidateInputAttribute), false).Cast<ValidateInputAttribute>().Single();

        Assert.True(attribute.IncludeChildren);
        Assert.Single(field.Validate());
        target.Parent.Child.Count = 3;
        Assert.Empty(field.Validate());
        Assert.False(new ValidateInputAttribute("x").ContinuousValidationCheck);
    }

    [Fact]
    public void RequiredCarriesSeverityAndResolvesMemberMessages()
    {
        var target = new RequiredModel { Title = "Pick one" };

        Assert.Equal(ValidationSeverity.Error,
            Assert.Single(Field(target, nameof(RequiredModel.Plain)).Validate()).Severity);
        var warned = Assert.Single(Field(target, nameof(RequiredModel.Warned)).Validate());
        Assert.Equal(ValidationSeverity.Warning, warned.Severity);
        Assert.Equal("Warned is required", warned.Message);
        var info = Assert.Single(Field(target, nameof(RequiredModel.Informed)).Validate());
        Assert.Equal((ValidationSeverity.Information, "Custom"), (info.Severity, info.Message));
        Assert.Equal("Pick one", Assert.Single(Field(target, nameof(RequiredModel.Referenced)).Validate()).Message);
        Assert.Equal("Alias", Assert.Single(Field(target, nameof(RequiredModel.Aliased)).Validate()).Message);
        Assert.Equal("Alias", new RequiredAttribute { ErrorMessage = "Alias" }.Message);
    }

    [Fact]
    public void RequiredResultKeepsItsSeverityForTheRenderer()
    {
        var field = Field(new RequiredModel(), nameof(RequiredModel.Warned));
        var context = new FormRenderContext();

        Assert.Equal(ValidationSeverity.Warning, context.RequiredResult("field", field, Pass.Pass1Build)!.Severity);
        Assert.Equal(ValidationSeverity.Warning, context.RequiredResult("field", field, Pass.Pass2Render)!.Severity);
        Assert.NotNull(Find(Render(context, field), "field/required/error"));
    }

    [Theory]
    [InlineData(ValidationSeverity.Information)]
    [InlineData(ValidationSeverity.Warning)]
    [InlineData(ValidationSeverity.Error)]
    public void EverySeverityHasADistinctGlyph(ValidationSeverity severity)
    {
        Assert.NotEmpty(ValidateInputDrawer.SeverityIcon(severity));
        Assert.Equal(3, new[]
        {
            ValidateInputDrawer.SeverityIcon(ValidationSeverity.Information),
            ValidateInputDrawer.SeverityIcon(ValidationSeverity.Warning),
            ValidateInputDrawer.SeverityIcon(ValidationSeverity.Error),
        }.Distinct().Count());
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

    static LayoutNode? Find(Gui gui, string id) => Walk(gui.RootNode!).FirstOrDefault(node => node.Id == id);

    static IEnumerable<LayoutNode> Walk(LayoutNode node) => node.Children.SelectMany(Walk).Prepend(node);

    static FormField Field(object target, string name) =>
        FormField.ForMember(target.GetType().GetMember(name)[0], target);

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Model
    {
        public string Title { get; set; } = "";
        [ValidateInput(nameof(Never), "Plain failure")] public int Plain { get; set; }
        [ValidateInput(nameof(Never), "Warn", InfoBoxType.Warning)] public int Warned { get; set; }
        [ValidateInput(nameof(Never), "Info", InfoBoxType.Info)] public int Informed { get; set; }
        [ValidateInput(nameof(Never), "$" + nameof(Title))] public int Referenced { get; set; }
        [ValidateInput(nameof(CheckMessage), "fallback", InfoBoxType.Info)] public int MessageOnly { get; set; }
        [ValidateInput(nameof(Check))] public int Dynamic { get; set; }
        [ValidateInput(nameof(ChildCountIsSet), "Child is empty")] public Holder Parent { get; set; } = new();

        bool Never() => false;

        bool CheckMessage(int value, ref string message)
        {
            message += "!";
            return false;
        }

        bool Check(int value, ref string message, ref InfoBoxType? type)
        {
            if (value < 0)
            {
                message = $"{value} is negative";
                return false;
            }

            if (value == 0)
            {
                message = "zero is suspicious";
                type = InfoBoxType.Warning;
                return false;
            }

            return true;
        }

        bool ChildCountIsSet(Holder value) => value.Child.Count > 0;
    }

    sealed class Holder
    {
        public Counter Child { get; set; } = new();
    }

    sealed class Counter
    {
        public int Count { get; set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class RequiredModel
    {
        public string Title { get; set; } = "";
        [Required] public string? Plain { get; set; }
        [Required(InfoBoxType.Warning)] public string? Warned { get; set; }
        [Required("Custom", InfoBoxType.Info)] public string? Informed { get; set; }
        [Required("$" + nameof(Title))] public string? Referenced { get; set; }
        [Required(ErrorMessage = "Alias")] public string? Aliased { get; set; }
    }
}
