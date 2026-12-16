using Autoformers;
using Guinevere.Tests.Mocks;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>
/// Checks that a <c>[GUIColor]</c> member reference resolves to a <see cref="System.Drawing.Color"/> or a color, and
/// that an unusable reference is reported and falls back to magenta, the attribute's own default.
/// </summary>
public sealed class GuiColorDynamicTests
{
    static readonly Color Magenta = Color.FromArgb(255, 255, 0, 255);
    static readonly Color Red = Color.FromArgb(255, 255, 0, 0);
    static readonly Color Green = Color.FromArgb(255, 0, 255, 0);

    [Fact]
    public void SystemDrawingColorMemberTintsTheTextWithItsChannelsAndAlpha()
    {
        var failures = new List<FormFailure>();

        var (text, surface) = Sample(new Tints(), nameof(Tints.FromSystemDrawing), failures);

        Assert.Equal(Color.FromArgb(200, 10, 20, 30), text);
        Assert.Empty(failures);
        var themeSurface = ExcaliburStyles.TokenColor(new Gui(), "surface");
        Assert.Equal(GuiColorDrawer.Blend(themeSurface, text, 0.25f), surface);
    }

    [Theory]
    [InlineData(7)]
    [InlineData("red")]
    public void WrongTypeMemberReportsAPresentationFailureAndFallsBackToMagenta(object value)
    {
        var failures = new List<FormFailure>();

        var (text, _) = Sample(new Tints { Source = value }, nameof(Tints.FromSource), failures);

        Assert.Equal(Magenta, text);
        var failure = Reported(failures);
        Assert.Equal(FormFailureKind.Presentation, failure.Kind);
        Assert.Equal(nameof(Tints.FromSource), failure.Member);
        Assert.Contains("must return a color", failure.Exception.Message);
    }

    [Fact]
    public void WrongTypeWithoutAFailureReporterStillFallsBackToMagenta()
    {
        var (text, _) = Sample(new Tints { Source = 7 }, nameof(Tints.FromSource), null);

        Assert.Equal(Magenta, text);
    }

    [Fact]
    public void MissingMemberReportsAPresentationFailureAndFallsBackToMagenta()
    {
        var failures = new List<FormFailure>();

        var (text, _) = Sample(new Tints(), nameof(Tints.FromMissing), failures);

        Assert.Equal(Magenta, text);
        var failure = Reported(failures);
        Assert.Equal(FormFailureKind.Presentation, failure.Kind);
        Assert.Contains("'NoSuchColor' was not found", failure.Exception.Message);
    }

    [Fact]
    public void ThrowingMemberReportsItsOwnExceptionAndFallsBackToMagenta()
    {
        var failures = new List<FormFailure>();

        var (text, _) = Sample(new Tints(), nameof(Tints.FromThrowing), failures);

        Assert.Equal(Magenta, text);
        var failure = Reported(failures);
        Assert.Equal(FormFailureKind.Presentation, failure.Kind);
        Assert.Equal("Color failed", Assert.IsType<InvalidOperationException>(failure.Exception).Message);
    }

    [Fact]
    public void FailingMemberIsReportedOncePerFrameAcrossFrames()
    {
        var failures = new List<FormFailure>();
        var field = Field(new Tints { Source = 7 }, nameof(Tints.FromSource), failures);
        var context = new FormRenderContext();
        using var harness = new FrameHarness(600, 600);
        void Draw(Gui gui) => gui.FormField(field, "f0", context);

        for (var frame = 0; frame < 3; frame++)
        {
            harness.Frame(Draw);
        }

        Assert.Equal(3, failures.Count);
    }

    [Fact]
    public void ChangedColorMemberTintsTheNextFrame()
    {
        var samples = new Dictionary<string, (Color Text, Color Surface)>();
        var drawers = new FormDrawers();
        using var _ = drawers.Add(field => field.Name == nameof(Tints.FromSource), new Probe(samples));
        var context = new FormRenderContext { Drawers = drawers };
        var target = new Tints { Source = Red };
        var field = Field(target, nameof(Tints.FromSource), null);
        using var harness = new FrameHarness(600, 600);
        void Draw(Gui gui) => gui.FormField(field, "f0", context);

        harness.Frame(Draw);
        Assert.Equal(Red, samples[nameof(Tints.FromSource)].Text);

        target.Source = Green;
        harness.Frame(Draw);
        Assert.Equal(Green, samples[nameof(Tints.FromSource)].Text);
    }

    [Fact]
    public void FailingButtonMemberIsReportedOncePerFrameAndTintsFromTheNextValue()
    {
        var failures = new List<FormFailure>();
        var target = new Actions { Tone = 7 };
        var form = FormBuilder.Build(target, new FormOptions { FailureReporter = failures.Add });
        using var harness = new FrameHarness(600, 600);
        void Draw(Gui gui) => gui.Form(form, "form");

        harness.Frame(Draw);
        Assert.Single(failures);
        Assert.Equal(Magenta, ButtonTint(harness.Gui, "Tinted"));

        target.Tone = Green;
        harness.Frame(Draw);
        Assert.Single(failures);
        Assert.Equal(Green, ButtonTint(harness.Gui, "Tinted"));

        target.Tone = 7;
        harness.Frame(Draw);
        Assert.Equal(2, failures.Count);
        Assert.Equal(Magenta, ButtonTint(harness.Gui, "Tinted"));
    }

    /// <summary>The single failure of a frame: both passes share the resolved color, so it is reported once.</summary>
    static FormFailure Reported(List<FormFailure> failures)
    {
        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Presentation, failure.Kind);
        return failure;
    }

    static Color ButtonTint(Gui gui, string identity) => Walk(gui.RootNode!)
        .First(node => node.Id.EndsWith($"/b{identity}", StringComparison.Ordinal))
        .Scope.Get<StyleValue<FormTint, Color>>().Value;

    static IEnumerable<LayoutNode> Walk(LayoutNode node) => node.Children.SelectMany(Walk).Prepend(node);

    static (Color Text, Color Surface) Sample(object target, string member, List<FormFailure>? failures)
    {
        var samples = new Dictionary<string, (Color Text, Color Surface)>();
        var drawers = new FormDrawers();
        using var _ = drawers.Add(field => field.Name == member, new Probe(samples));
        Render(new FormRenderContext { Drawers = drawers }, Field(target, member, failures));
        return samples[member];
    }

    static void Render(FormRenderContext context, FormField field)
    {
        using var harness = new FrameHarness(600, 600);
        void Draw(Gui gui) => gui.FormField(field, "f0", context);
        harness.Frame(Draw);
    }

    static FormField Field(object target, string name, List<FormFailure>? failures) =>
        FormField.ForMember(target.GetType().GetMember(name)[0], target, Options(failures));

    /// <summary>Collects failures into the list, or discards them when the list is null.</summary>
    static FormOptions Options(List<FormFailure>? failures)
    {
        if (failures is null)
        {
            return new FormOptions();
        }

        return new FormOptions { FailureReporter = failures.Add };
    }

    /// <summary>Records each sampled field's resolved text and surface, keyed by field name.</summary>
    sealed class Probe(Dictionary<string, (Color Text, Color Surface)> samples) : IPropertyDrawer
    {
        public void Draw(Gui gui, FormField field, string id, FormRenderContext context)
        {
            var style = new FormStyle(gui);
            samples[field.Name] = (style.Ink, style.Field);
        }

        public bool DrawValue(Gui gui, FormField field, string id, FormRenderContext context) => false;
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Tints
    {
        public object? Source { get; set; }

        [GuiColor(nameof(SystemColor))] public int FromSystemDrawing { get; set; }
        [GuiColor(nameof(Source))] public int FromSource { get; set; }
        [GuiColor("NoSuchColor")] public int FromMissing { get; set; }
        [GuiColor(nameof(Explode))] public int FromThrowing { get; set; }

        System.Drawing.Color SystemColor() => System.Drawing.Color.FromArgb(200, 10, 20, 30);

        System.Drawing.Color Explode() => throw new InvalidOperationException("Color failed");
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Actions
    {
        public object? Tone { get; set; }

        [Button("Tinted"), GuiColor(nameof(Tone))] public void Tinted() { }
    }
}
