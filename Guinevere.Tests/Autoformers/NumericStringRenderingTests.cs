using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class NumericStringRenderingTests
{
    [Fact]
    public void IntegralNumericSliderRendersAndEdits()
    {
        using var harness = new FrameHarness(600, 400);
        var target = new Settings();
        var field = Field(target, nameof(Settings.Integer));
        void Draw(Gui gui) => gui.FormField(field, "integer");

        harness.Frame(Draw);
        var slider = Find(harness.Gui.RootNode!, "integer/slider");
        Assert.NotNull(slider);
        harness.Click(Draw, new Vector2(slider.Rect.X + slider.Rect.W - 3f, slider.Rect.Center.Y));

        Assert.True(Convert.ToDouble(field.GetValue()) > 2d);
    }

    [Fact]
    public void FractionalNumericSliderRenders()
    {
        using var harness = new FrameHarness(600, 400);
        var field = Field(new Settings(), nameof(Settings.Decimal));
        void Draw(Gui gui) => gui.FormField(field, "decimal");

        harness.Frame(Draw);

        Assert.NotNull(Find(harness.Gui.RootNode!, "decimal/slider"));
    }

    [Fact]
    public void NumericSliderClampsValuesToAttributeBounds()
    {
        using var harness = new FrameHarness(600, 400);
        var target = new Settings { Integer = 99 };
        var field = Field(target, nameof(Settings.Integer));
        void Draw(Gui gui) => gui.FormField(field, "integer");

        harness.Frame(Draw);

        Assert.NotNull(Find(harness.Gui.RootNode!, "integer/slider"));
        Assert.Equal(99, target.Integer);
    }

    [Fact]
    public void DisjointNumericSliderBoundsFallBackToTheNumberEditor()
    {
        using var harness = new FrameHarness(600, 400);
        var field = Field(new Settings(), nameof(Settings.Invalid));
        void Draw(Gui gui) => gui.FormField(field, "invalid");

        harness.Frame(Draw);

        Assert.Null(Find(harness.Gui.RootNode!, "invalid/slider"));
        Assert.NotNull(Find(harness.Gui.RootNode!, "invalid/num"));
    }

    [Fact]
    public void NumericRangeWithDisjointBoundsRendersNoSliders()
    {
        using var harness = new FrameHarness(600, 400);
        var field = Field(new Settings(), nameof(Settings.DisjointRange));
        void Draw(Gui gui) => gui.FormField(field, "range");

        harness.Frame(Draw);

        Assert.Null(Find(harness.Gui.RootNode!, "range/minimum"));
        Assert.Null(Find(harness.Gui.RootNode!, "range/maximum"));
    }

    [Fact]
    public void NullNumericRangeRendersNoSliders()
    {
        using var harness = new FrameHarness(600, 400);
        var field = Field(new Settings(), nameof(Settings.EmptyRange));
        void Draw(Gui gui) => gui.FormField(field, "empty");

        harness.Frame(Draw);

        Assert.Null(Find(harness.Gui.RootNode!, "empty/minimum"));
        Assert.Null(Find(harness.Gui.RootNode!, "empty/maximum"));
    }

    [Fact]
    public void ReadOnlyNumericRangeRendersWithoutSliders()
    {
        using var harness = new FrameHarness(600, 400);
        var field = Field(new Settings(), nameof(Settings.Amount), new FormOptions { ReadOnly = true });
        void Draw(Gui gui) => gui.FormField(field, "readonly-range");

        harness.Frame(Draw);

        Assert.Null(Find(harness.Gui.RootNode!, "readonly-range/minimum"));
        Assert.Null(Find(harness.Gui.RootNode!, "readonly-range/maximum"));
    }

    [Fact]
    public void MixedNumericSliderEditsEverySource()
    {
        using var harness = new FrameHarness(600, 400);
        var first = new Settings { Integer = 2 };
        var second = new Settings { Integer = 5 };
        var field = FormField.Combine([Field(first, nameof(Settings.Integer)), Field(second, nameof(Settings.Integer))]);
        void Draw(Gui gui) => gui.FormField(field, "mixed");

        harness.Frame(Draw);
        Assert.True(field.HasMixedValue);
        var slider = Find(harness.Gui.RootNode!, "mixed/slider")!;
        harness.Click(Draw, new Vector2(slider.Rect.X + slider.Rect.W - 3f, slider.Rect.Center.Y));

        Assert.Equal(first.Integer, second.Integer);
        Assert.False(field.HasMixedValue);
    }

    [Fact]
    public void ReadOnlyNumericSliderRendersSummaryWithoutSlider()
    {
        using var harness = new FrameHarness(600, 400);
        var field = Field(new Settings(), nameof(Settings.Integer), new FormOptions { ReadOnly = true });
        void Draw(Gui gui) => gui.FormField(field, "readonly");

        harness.Frame(Draw);

        Assert.Null(Find(harness.Gui.RootNode!, "readonly/slider"));
        Assert.NotNull(Find(harness.Gui.RootNode!, "readonly/editor"));
    }

    /// <summary>Both editable primitive drawers and the summary drawer show read-only values.</summary>
    [Fact]
    public void PrimitiveValueDrawerAndSummaryBothRenderReadOnlyValues()
    {
        using var harness = new FrameHarness(600, 400);
        var field = Field(new Settings(), nameof(Settings.Count), new FormOptions { ReadOnly = true });
        var context = new FormRenderContext();
        void Draw(Gui gui)
        {
            using (gui.Node(-1, -1, "drawers").Direction(Axis.Vertical).Enter())
            {
                Assert.True(BuiltinDrawers.For(typeof(int)).DrawValue(gui, field, "primitive", context));
                Assert.True(BuiltinDrawers.Summary.DrawValue(gui, field, "summary", context));
            }
        }

        harness.Frame(Draw);
    }

    [Fact]
    public void NumericEditorAcceptsTypedValuesWithinItsRange()
    {
        using var harness = new FrameHarness(600, 400);
        var target = new Settings { Count = 2 };
        var field = Field(target, nameof(Settings.Count));
        void Draw(Gui gui) => gui.FormField(field, "count");

        harness.Frame(Draw);
        harness.Click(Draw, Find(harness.Gui.RootNode!, "count/num")!.Rect.Center);
        harness.Input.PressKey(KeyboardKey.LeftControl);
        harness.Input.PressKey(KeyboardKey.A);
        harness.Frame(Draw);
        harness.Input.ReleaseKey(KeyboardKey.A);
        harness.Input.ReleaseKey(KeyboardKey.LeftControl);
        harness.Input.TypeText("7");
        harness.Frame(Draw);
        harness.Input.PressKey(KeyboardKey.Enter);
        harness.Frame(Draw);

        Assert.Equal(7, target.Count);
    }

    [Fact]
    public void ImmediateStringInputWritesChanges()
    {
        using var harness = new FrameHarness(600, 400);
        var target = new Settings();
        var field = Field(target, nameof(Settings.Text));
        void Draw(Gui gui) => gui.FormField(field, "text");

        harness.Frame(Draw);
        harness.Click(Draw, Find(harness.Gui.RootNode!, "text/text")!.Rect.Center);
        harness.Input.TypeText("changed");
        harness.Frame(Draw);

        Assert.Equal("changed", target.Text);
    }

    static FormField Field(object target, string name, FormOptions? options = null) =>
        FormField.ForMember(target.GetType().GetProperty(name)!, target, options);

    static LayoutNode? Find(LayoutNode node, string id) =>
        node.Id == id ? node : node.Children.Select(child => Find(child, id)).FirstOrDefault(static child => child is not null);

    sealed class Settings
    {
        [MinMaxSlider(0, 10)] public int Integer { get; set; } = 2;
        [MinMaxSlider(-1, 1)] public decimal Decimal { get; set; } = 0m;
        [Range(0, 10), MinMaxSlider(20, 30)] public int Invalid { get; set; } = 2;
        [Range(0, 10), MinMaxSlider(20, 30)]
        public NumericRange<int> DisjointRange { get; set; } = new(2, 8);

        public NumericRange<int> Amount { get; set; } = new(2, 8);

        public NumericRange<int>? EmptyRange { get; set; }

        [Range(0, 10)] public int Count { get; set; }
        public string Text { get; set; } = string.Empty;
    }
}
