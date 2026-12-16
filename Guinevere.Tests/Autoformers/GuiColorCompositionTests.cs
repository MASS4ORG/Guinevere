using Autoformers;
using Guinevere.Tests.Mocks;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>
/// Checks that <c>[GUIColor]</c> multiplies into a tint from an enclosing member, and that it tints a
/// <c>[Button]</c> method's control.
/// </summary>
public sealed class GuiColorCompositionTests
{
    static readonly Color Orange = Color.FromArgb(255, 255, 128, 0);
    static readonly Color Green = Color.FromArgb(255, 0, 255, 0);

    [Fact]
    public void MultiplyKeepsColorsUnderWhiteAndRoundsChannels()
    {
        Assert.Equal(Orange, GuiColorDrawer.Multiply(Color.White, Orange));
        Assert.Equal(Color.FromArgb(255, 0, 128, 0), GuiColorDrawer.Multiply(Orange, Green));
        Assert.Equal(Color.FromArgb(64, 255, 255, 255),
            GuiColorDrawer.Multiply(Color.FromArgb(128, 255, 255, 255), Color.FromArgb(128, 255, 255, 255)));
    }

    [Fact]
    public void NestedTintMultipliesIntoTheEnclosingText()
    {
        var samples = new Dictionary<string, (Color Text, Color Surface)>();
        var drawers = new FormDrawers();
        using var _ = drawers.Add(static field => field.Name is nameof(Inner.Tinted) or nameof(Inner.Plain),
            new Probe(samples));

        Render(new FormRenderContext { Drawers = drawers }, Field(new Outer(), nameof(Outer.Nested)));

        Assert.Equal(Orange, samples[nameof(Inner.Plain)].Text);
        Assert.Equal(Color.FromArgb(255, 0, 128, 0), samples[nameof(Inner.Tinted)].Text);
    }

    [Fact]
    public void NestedTintBlendsItsSurfaceFromTheEnclosingSurface()
    {
        var bare = Sample(new Bare(), nameof(Bare.Nested), nameof(Inner.Plain));
        var enclosing = GuiColorDrawer.Blend(bare.Surface, Orange, 0.25f);
        var composed = Color.FromArgb(255, 0, 128, 0);

        var outer = Sample(new Outer(), nameof(Outer.Nested), nameof(Inner.Plain));
        var inner = Sample(new Outer(), nameof(Outer.Nested), nameof(Inner.Tinted));

        Assert.Equal(enclosing, outer.Surface);
        Assert.Equal(GuiColorDrawer.Blend(enclosing, composed, 0.25f), inner.Surface);
    }

    [Fact]
    public void ButtonGuiColorTintsItsControlAndAColorMemberCanResolveIt()
    {
        using var harness = new FrameHarness(600, 600);
        var form = FormBuilder.Build(new Actions());
        void Draw(Gui gui) => gui.Form(form, "form");

        harness.Frame(Draw);

        Assert.Equal(Color.FromArgb(255, 255, 0, 0), TintOf(harness.Gui, "Apply"));
        Assert.Equal(Color.FromArgb(255, 0, 255, 0), TintOf(harness.Gui, "Named"));
        Assert.Equal(Color.White, TintOf(harness.Gui, "Plain"));
    }

    static (Color Text, Color Surface) Sample(object target, string member, string nested)
    {
        var samples = new Dictionary<string, (Color Text, Color Surface)>();
        var drawers = new FormDrawers();
        using var _ = drawers.Add(field => field.Name == nested, new Probe(samples));
        Render(new FormRenderContext { Drawers = drawers }, Field(target, member));
        return samples[nested];
    }

    static Color TintOf(Gui gui, string identity) =>
        FindAction(gui, identity)!.Scope.Get<StyleValue<FormTint, Color>>().Value;

    static void Render(FormRenderContext context, FormField field)
    {
        using var harness = new FrameHarness(600, 600);
        void Draw(Gui gui) => gui.FormField(field, "f0", context);
        harness.Frame(Draw);
    }

    static FormField Field(object target, string name) =>
        FormField.ForMember(target.GetType().GetMember(name)[0], target, null);

    static LayoutNode? FindAction(Gui gui, string identity) =>
        Walk(gui.RootNode!).FirstOrDefault(node => node.Id.EndsWith($"/b{identity}", StringComparison.Ordinal));

    static IEnumerable<LayoutNode> Walk(LayoutNode node) => node.Children.SelectMany(Walk).Prepend(node);

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Inner
    {
        [GuiColor(0f, 1f, 0f)] public int Tinted { get; set; }
        public int Plain { get; set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Outer
    {
        [GuiColor("#FF8000")] public Inner Nested { get; set; } = new();
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Bare
    {
        public Inner Nested { get; set; } = new();
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Actions
    {
        [Button("Apply"), GuiColor("#FF0000")] public void Apply() { }
        [Button("Plain")] public void Plain() { }
        [Button("Named"), GuiColor(nameof(Tone))] public void Named() { }
        Color Tone() => Color.FromArgb(255, 0, 255, 0);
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
}
