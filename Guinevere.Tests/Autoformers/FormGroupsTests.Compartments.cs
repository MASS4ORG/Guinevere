using Autoformers;
using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Autoformers;

public partial class FormGroupsTests
{
    [Fact]
    public void NestedObjectsDrawInACompartmentHoldingHeadingAndBody()
    {
        var gui = Render(new FormRenderContext(), Field(new Outer(), nameof(Outer.Middle)));
        var box = Walk(Find(gui, "f0/box")!).ToList();

        Assert.Contains(Find(gui, "f0/head")!, box);
        Assert.Contains(Find(gui, "f0/body")!, box);
    }

    [Fact]
    public void CompartmentBodyIsIndentedAndSitsRightUnderItsHeading()
    {
        var gui = Render(new FormRenderContext(), Field(new Outer(), nameof(Outer.Middle)));
        var head = Find(gui, "f0/head")!.Rect;
        var body = Find(gui, "f0/body")!.Rect;

        Assert.Equal(head.X + FormIndent.Default, body.X, 0.5f);
        Assert.InRange(body.Y - (head.Y + head.H), 0f, 4f);
    }

    [Fact]
    public void FoldedCompartmentKeepsOnlyItsHeading()
    {
        var gui = Render(new FormRenderContext { Collapsed = { "f0" } }, Field(new Outer(), nameof(Outer.Middle)));

        Assert.NotNull(Find(gui, "f0/box"));
        Assert.NotNull(Find(gui, "f0/head"));
        Assert.Null(Find(gui, "f0/body"));
    }

    [Fact]
    public void VectorAxisLabelsAlignWithTheirNumberEditors()
    {
        var target = new VectorSettings();
        var gui = Render(new FormRenderContext(), Field(target, nameof(VectorSettings.Offset)));
        var axis = Assert.Single(Find(gui, "f0/a0/axis")!.Children).Rect;
        var editor = Find(gui, "f0/a0")!.Rect;

        Assert.Equal(editor.Y + editor.H / 2f, axis.Y + axis.H / 2f, 0.5f);
    }

    [Fact]
    public void SuffixLabelAddsAStyledValueSuffix()
    {
        var gui = Render(new FormRenderContext(), Field(new SuffixSettings(), nameof(SuffixSettings.Speed)));
        var suffix = Find(gui, "f0/suffix");

        Assert.NotNull(suffix);
        Assert.Equal("form-suffix", suffix.StyleTarget?.Type);
        Assert.True(suffix.Rect.W > 0f);
    }

    [Fact]
    public void AttributeGroupsAlsoRenderInsideNestedForms()
    {
        var gui = Render(new FormRenderContext(), Field(new NestedGroups(), nameof(NestedGroups.Options)));

        Assert.NotNull(Find(gui, "f0/group0/head"));
        Assert.NotNull(Find(gui, "f0/group0/body"));
        Assert.NotNull(Find(gui, "f0/group0/f0"));
        Assert.NotNull(Find(gui, "f0/group0/f1"));
    }

    [Fact]
    public void AttributeGroupDrawsItsFieldsWhenCalledDirectly()
    {
        using var harness = new FrameHarness(800, 600);
        var field = Field(new GroupOptions(), nameof(GroupOptions.VSync));
        var context = new FormRenderContext();
        void Draw(Gui gui)
        {
            using (gui.Node(-1, -1, "root").ExpandWidth().Direction(Axis.Vertical).Enter())
            {
                FormGroups.DrawAttributeGroup(gui, "Direct", "direct", FormGroupKind.Box, true, [field], context);
            }
        }

        harness.Frame(Draw);
        harness.Frame(Draw);

        Assert.NotNull(Find(harness.Gui, "direct/head"));
        Assert.NotNull(Find(harness.Gui, "direct/f0"));
    }

    [Fact]
    public void NestingDepthGrowsPerCompartmentAndStaysStableAcrossPasses()
    {
        var seen = new Dictionary<string, int>();
        var drawers = new FormDrawers();
        using var _ = drawers.Add(static field => field.ValueType == typeof(int), new DepthProbe(seen));
        var target = new Outer();

        Render(new FormRenderContext { Drawers = drawers }, Field(target, nameof(Outer.Top)),
            Field(target, nameof(Outer.Middle)));

        Assert.Equal(0, seen[nameof(Outer.Top)]);
        Assert.Equal(1, seen[nameof(Middle.Level)]);
        Assert.Equal(2, seen[nameof(Inner.Deep)]);
    }

    [Fact]
    public void CompartmentFillAlternatesWithDepth()
    {
        var background = Color.FromArgb(255, 242, 242, 242);
        var ink = Color.Black;

        Assert.NotEqual(background, FormGroups.CompartmentFill(background, ink, 0));
        Assert.NotEqual(FormGroups.CompartmentFill(background, ink, 0), FormGroups.CompartmentFill(background, ink, 1));
        Assert.Equal(FormGroups.CompartmentFill(background, ink, 0), FormGroups.CompartmentFill(background, ink, 2));
    }

    [Fact]
    public void NestedObjectsInCollectionEntriesGetCompartments()
    {
        var gui = Render(new FormRenderContext(), Field(new Outer(), nameof(Outer.Items)));

        Assert.NotNull(Find(gui, "f0/entry0/box"));
    }
}
