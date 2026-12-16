using Autoformers;
using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Autoformers;

public partial class FormRendererTests
{
    [Theory]
    [InlineData(nameof(Settings.Flat))]
    [InlineData(nameof(Settings.Position))]
    [InlineData(nameof(Settings.Spatial))]
    public void DraggingAVectorAxisLabelChangesThatAxis(string member)
    {
        using var harness = new FrameHarness(600, 400);
        var target = new Settings();
        var field = Field(target, member);
        void Draw(Gui gui) => gui.FormField(field, "pos");

        harness.Frame(Draw);
        Drag(harness, Draw, FrameHarness.Center(Find(harness.Gui, "pos/a0/axis")!), 20f);

        var (x, y) = field.GetValue() switch
        {
            Vector2 v => (v.X, v.Y),
            Vector3 v => (v.X, v.Y),
            Vector4 v => (v.X, v.Y),
            _ => (0f, 0f),
        };
        Assert.True(x > 0f);
        Assert.Equal(0f, y);
    }

    /// <summary>A saturated member does not prevent the other selected values from being scrubbed.</summary>
    [Fact]
    public void MixedScrubbingClampsEachOwnerIndependently()
    {
        using var harness = new FrameHarness(600, 400);
        var first = new Settings { Small = byte.MaxValue };
        var second = new Settings { Small = 10 };
        var field = FormField.Combine([Field(first, nameof(Settings.Small)), Field(second, nameof(Settings.Small))]);
        void Draw(Gui gui) => gui.FormField(field, "small");
        harness.Frame(Draw);
        Drag(harness, Draw, FrameHarness.Center(Find(harness.Gui, "small/label")!), 20f);
        Assert.Equal(byte.MaxValue, first.Small);
        Assert.True(second.Small > 10);
        Assert.True(field.HasMixedValue);
    }

    [Fact]
    public void DraggingANumberLabelScrubsWithinTheTypeRange()
    {
        using var harness = new FrameHarness(600, 400);
        var target = new Settings();
        var field = Field(target, nameof(Settings.Small));
        void Draw(Gui gui) => gui.FormField(field, "small");

        harness.Frame(Draw);
        Drag(harness, Draw, FrameHarness.Center(Find(harness.Gui, "small/label")!), 400f);

        Assert.Equal(byte.MaxValue, target.Small);
    }

    [Fact]
    public void VectorRowWritesThroughAndTouchesTheOwner()
    {
        using var harness = new FrameHarness(600, 400);
        var target = new Settings();
        var touched = new List<object>();
        var owner = Field(target, nameof(Settings.Inner), new FormOptions { MutationNotifier = touched.Add });
        var written = Vector3.Zero;
        var context = new FormRenderContext { IsModified = _ => true };
        void Draw(Gui gui)
        {
            FormControls.VectorRow(gui, "v2", "V2", Vector2.Zero, _ => { }, owner, context);
            FormControls.VectorRow(gui, "v3", "V3", written, v => written = v, owner, context);
            FormControls.VectorRow(gui, "v4", "V4", Vector4.Zero, _ => { }, owner);
        }

        harness.Frame(Draw);
        Drag(harness, Draw, FrameHarness.Center(Find(harness.Gui, "v3/a1/axis")!), 20f);

        Assert.True(written.Y > 0f);
        Assert.NotEmpty(touched);
    }

    [Fact]
    public void PopupAnchorStaysInsideTheWindow()
    {
        using var harness = new FrameHarness();

        Assert.Equal(new Vector2(10, 30), PopupAnchor.Below(harness.Gui, new Rect(10, 10, 50, 20), 100, 50));
        Assert.Equal(new Vector2(300, 220), PopupAnchor.Below(harness.Gui, new Rect(390, 290, 50, 20), 100, 50));
    }

    [Fact]
    public void ToNumberSaturatesAtTheTypeLimits()
    {
        Assert.Equal(byte.MaxValue, FormControls.ToNumber(1000, typeof(byte)));
        Assert.Equal(byte.MinValue, FormControls.ToNumber(-5, typeof(byte)));
        Assert.Equal((float.MinValue, float.MaxValue), FormControls.TypeRange(typeof(Vector2)));
    }
}
