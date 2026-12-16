using System.Reflection;
using System.Reflection.Emit;
using Autoformers;
using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Autoformers;

public partial class FormGroupsTests
{
    [Fact]
    public void ToggleGroupKeepsMembersVisibleAndDisablesThemUntilEnabled()
    {
        using var harness = new FrameHarness(800, 1200);
        var target = new VarietySettings();
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target), "toggle", context);

        harness.Frame(Draw);
        Assert.NotNull(Find(harness.Gui, "toggle/s0/group5/body"));
        Assert.NotNull(Find(harness.Gui, "toggle/s0/group5/head"));
        Assert.Equal(0, target.Toggle);
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "toggle/s0/group5/f0")!));
        Assert.Equal(0, target.Toggle);
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "toggle/s0/group5/enabled")!));
        harness.Frame(Draw);
        Assert.True(target.Enabled);
        Assert.NotNull(Find(harness.Gui, "toggle/s0/group5/body"));
    }

    [Fact]
    public void ToggleControllerCanBeAVisibleMemberOfItsOwnGroup()
    {
        using var harness = new FrameHarness(800, 800);
        var target = new ToggleControllerMemberSettings();
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target), "toggle-member", context);

        harness.Frame(Draw);

        Assert.NotNull(Find(harness.Gui, "toggle-member/s0/group0/body"));
        Assert.NotNull(Find(harness.Gui, "toggle-member/s0/group0/f0"));
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "toggle-member/s0/group0/enabled")!));
        Assert.True(target.Enabled);
    }

    [Fact]
    public void ToggleGroupSupportsDynamicCustomTitlesAndMultiObjectControllers()
    {
        using var harness = new FrameHarness(800, 800);
        var first = new ToggleTitleSettings { GroupTitle = "Shared title" };
        var second = new ToggleTitleSettings { GroupTitle = "Shared title" };
        var fields = FormBuilder.Section(first, "Toggle").Fields.Select(field =>
        {
            var other = FormBuilder.Section(second, "Toggle").Fields.Single(candidate => candidate.Name == field.Name);
            return FormField.Combine([field, other]);
        }).ToArray();
        var model = new FormModel(first, [new FormSection("Toggle", first, fields)]);
        var context = new FormRenderContext();

        harness.Frame(gui => gui.Form(model, "toggle-title", context));

        Assert.NotNull(Find(harness.Gui, "toggle-title/s0/group0/head"));
        Assert.NotNull(Find(harness.Gui, "toggle-title/s0/group0/body"));
        harness.Click(gui => gui.Form(model, "toggle-title", context),
            FrameHarness.Center(Find(harness.Gui, "toggle-title/s0/group0/enabled")!));
        Assert.True(first.Enabled);
        Assert.True(second.Enabled);
    }

    [Fact]
    public void NonBooleanToggleControllerReportsConditionFailureAndHidesGroup()
    {
        using var harness = new FrameHarness(800, 600);
        var failures = new List<FormFailure>();
        var target = new NonBooleanToggleSettings();
        var options = new FormOptions { FailureReporter = failures.Add };
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target, options), "invalid-toggle", context);

        harness.Frame(Draw);

        Assert.Null(Find(harness.Gui, "invalid-toggle/s0/group0/body"));
        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Condition, failure.Kind);
        Assert.Equal(nameof(NonBooleanToggleSettings.Number), failure.Member);
        Assert.Contains("boolean", failure.Exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A missing toggle controller reports a condition failure and keeps the group hidden.</summary>
    [Fact]
    public void MissingToggleControllerReportsConditionFailureAndHidesGroup()
    {
        using var harness = new FrameHarness(800, 600);
        var failures = new List<FormFailure>();
        var target = new MissingToggleSettings();
        var options = new FormOptions { FailureReporter = failures.Add };
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target, options), "missing-toggle", context);

        harness.Frame(Draw);

        Assert.Null(Find(harness.Gui, "missing-toggle/s0/group0/body"));
        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Condition, failure.Kind);
        Assert.Equal("Missing", failure.Member);
        Assert.Contains("boolean", failure.Exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AmbiguousToggleControllerIsRejected()
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("ToggleControllerTests"),
            AssemblyBuilderAccess.Run);
        var module = assembly.DefineDynamicModule("main");
        var type = module.DefineType("AmbiguousController", TypeAttributes.Public);
        type.DefineField("Enabled", typeof(bool), FieldAttributes.Public);
        var property = type.DefineProperty("Enabled", PropertyAttributes.None, typeof(bool), Type.EmptyTypes);
        var getter = type.DefineMethod("get_Enabled", MethodAttributes.Public | MethodAttributes.SpecialName
            | MethodAttributes.HideBySig, typeof(bool), Type.EmptyTypes);
        getter.GetILGenerator().Emit(OpCodes.Ldc_I4_0);
        getter.GetILGenerator().Emit(OpCodes.Ret);
        property.SetGetMethod(getter);

        var finder = typeof(FormGroups).GetMethod("FindToggleController", BindingFlags.NonPublic | BindingFlags.Static)!;
        var exception = Assert.Throws<TargetInvocationException>(() => finder.Invoke(null, [type.CreateType()!, "Enabled"]));

        Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Contains("ambiguous", exception.InnerException.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ToggleControllerCanBeInheritedAndIsWrittenOnClick()
    {
        using var harness = new FrameHarness(800, 600);
        var target = new InheritedToggleSettings();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target), "inherited-toggle", new FormRenderContext());

        harness.Frame(Draw);
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "inherited-toggle/s0/group0/enabled")!));

        Assert.True(target.IsEnabled);
        Assert.NotNull(Find(harness.Gui, "inherited-toggle/s0/group0/body"));
    }
}
