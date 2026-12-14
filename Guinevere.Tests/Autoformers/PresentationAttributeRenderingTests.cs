using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class PresentationAttributeRenderingTests
{
    [Fact]
    public void DynamicLabelSuffixAndConditionalInfoBoxUseOwnerValues()
    {
        using var harness = new FrameHarness(700, 500);
        var model = new Model { Caption = "Live caption", Unit = "kg", ShowHint = false };
        var field = Field(model, nameof(Model.Value));
        void Draw(Gui gui) => gui.FormField(field, "value");

        harness.Frame(Draw);
        Assert.Null(Find(harness.Gui.RootNode!, "value/info"));
        Assert.NotNull(Find(harness.Gui.RootNode!, "value/suffix"));
        Assert.Equal("Live caption", field.Label);
        Assert.Equal("kg", PresentationMember.Suffix(field));
        model.Unit = "lb";
        Assert.Equal("lb", PresentationMember.Suffix(field));

        model.ShowHint = true;
        harness.Frame(Draw);
        Assert.NotNull(Find(harness.Gui.RootNode!, "value/info"));
    }

    [Fact]
    public void DynamicPresentationCanCallAnOwnerMethod()
    {
        var model = new Model { Caption = "Live" };
        var field = Field(model, nameof(Model.MethodLabel));
        using var harness = new FrameHarness(700, 500);

        harness.Frame(gui => gui.FormField(field, "method-label"));

        Assert.Equal("Live!", field.Label);
    }

    [Fact]
    public void ConditionalPresentationKeepsItsValueAcrossBothPasses()
    {
        var context = new FormRenderContext();
        var enabled = true;

        Assert.True(context.PresentationCondition("info", Pass.Pass1Build, () => enabled));
        enabled = false;
        Assert.True(context.PresentationCondition("info", Pass.Pass2Render, () => enabled));
        Assert.False(context.PresentationCondition("info", Pass.Pass1Build, () => enabled));
    }

    [Fact]
    public void DynamicProgressBoundsScaleCurrentValue()
    {
        var model = new Model { Low = 20, High = 60, Progress = 40 };
        var field = Field(model, nameof(Model.Progress));

        Assert.Equal(0.5f, ProgressBarDrawer.Fraction(field,
            new ProgressBarAttribute(nameof(Model.Low), nameof(Model.High))));
    }

    [Fact]
    public void DynamicSliderBoundsResolveAndRejectInvalidIntervals()
    {
        var model = new Model { Low = 20, High = 60 };
        var field = Field(model, nameof(Model.Interval));
        var slider = new MinMaxSliderAttribute(nameof(Model.Low), nameof(Model.High));

        Assert.True(BuiltinDrawers.SliderBounds(field, slider, out var min, out var max));
        Assert.Equal((20d, 60d), (min, max));
        model.High = 20;
        Assert.False(BuiltinDrawers.SliderBounds(field, slider, out _, out _));
    }

    [Fact]
    public void SliderReadsPairedBoundsAndRejectsUnsupportedValues()
    {
        var model = new Model { Bounds = new(3, 9) };
        var field = Field(model, nameof(Model.Interval));

        Assert.True(BuiltinDrawers.SliderBounds(field, new MinMaxSliderAttribute(nameof(Model.Bounds)),
            out var min, out var max));
        Assert.Equal((3d, 9d), (min, max));
        Assert.False(BuiltinDrawers.SliderBounds(field, new MinMaxSliderAttribute(nameof(Model.Caption)), out _, out _));
    }

    [Fact]
    public void ShowFieldsRendersBothRangeEndpoints()
    {
        using var harness = new FrameHarness(700, 300);
        var model = new Model();
        var field = Field(model, nameof(Model.Interval));
        void Draw(Gui gui) => gui.FormField(field, "interval");

        harness.Frame(Draw);

        Assert.NotNull(Find(harness.Gui.RootNode!, "interval/minimum"));
        Assert.NotNull(Find(harness.Gui.RootNode!, "interval/maximum"));
        Assert.NotNull(Find(harness.Gui.RootNode!, "interval/minimum-field"));
        Assert.NotNull(Find(harness.Gui.RootNode!, "interval/maximum-field"));
    }

    [Fact]
    public void VectorRangeProvidesSlidersAndOptionalEndpointFields()
    {
        using var harness = new FrameHarness(700, 300);
        var model = new Model();
        var field = Field(model, nameof(Model.VectorInterval));

        harness.Frame(gui => gui.FormField(field, "vector-range"));

        Assert.NotNull(Find(harness.Gui.RootNode!, "vector-range/minimum"));
        Assert.NotNull(Find(harness.Gui.RootNode!, "vector-range/maximum"));
        Assert.NotNull(Find(harness.Gui.RootNode!, "vector-range/minimum-field"));
    }

    static FormField Field(Model model, string name) =>
        FormField.ForMember(typeof(Model).GetProperty(name)!, model);

    static LayoutNode? Find(LayoutNode node, string id) => node.Id == id ? node
        : node.Children.Select(child => Find(child, id)).FirstOrDefault(static child => child is not null);

    sealed class Model
    {
        public string Caption { get; set; } = "Value";
        [LabelText("$GetCaption")] public int MethodLabel { get; set; }
        string GetCaption() => Caption + "!";
        public string Unit { get; set; } = "kg";
        public bool ShowHint { get; set; }
        public int Low { get; set; }
        public Vector2 Bounds { get; set; }
        [MinMaxSlider(0, 100, showFields: true)] public Vector2 VectorInterval { get; set; } = new(25, 50);
        public int High { get; set; } = 100;
        public double Progress { get; set; }
        [LabelText("$Caption"), SuffixLabel("$Unit", overlay: true), InfoBox("Hint", visibleIfMemberName: nameof(ShowHint))]
        public int Value { get; set; }
        [MinMaxSlider(nameof(Low), nameof(High), showFields: true)]
        public NumericRange<int> Interval { get; set; } = new(25, 50);
    }
}
