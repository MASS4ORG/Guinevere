using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public partial class FormRendererTests
{
    [Fact]
    public void CollectionsNestedObjectsAndBuiltinsDrawTheirOwnNodes()
    {
        var target = new Settings();
        var gui = Render(new FormRenderContext(), Field(target, nameof(Settings.Names)),
            Field(target, nameof(Settings.Inner)), Field(target, nameof(Settings.Count)),
            Field(target, nameof(Settings.Mode)), Field(target, nameof(Settings.Title)),
            Field(target, nameof(Settings.Position)), Field(target, nameof(Settings.Tint)),
            Field(target, nameof(Settings.Locked)));

        Assert.NotNull(Find(gui, "f0/entry1"));
        Assert.NotNull(Find(gui, "f1/body"));
        Assert.NotEmpty(Find(gui, "f2/editor")!.Children);
        Assert.NotNull(Find(gui, "f5/a2/axis"));
        Assert.NotNull(Find(gui, "f6/swatch"));
    }

    [Fact]
    public void CanInlineFalseDrawsTheNestedObjectAsASummary()
    {
        var gui = Render(new FormRenderContext
        {
            CanInline =
            static _ => false
        }, Field(new Settings(), nameof(Settings.Inner)));

        Assert.Null(Find(gui, "f0/body"));
        Assert.NotNull(Find(gui, "f0/label"));
    }

    [Fact]
    public void FoldedGroupsDrawNoBody()
    {
        var context = new FormRenderContext { Collapsed = { "f0", "f1" } };
        var target = new Settings();
        var gui = Render(context, Field(target, nameof(Settings.Names)), Field(target, nameof(Settings.Inner)));

        Assert.Null(Find(gui, "f0/entry0"));
        Assert.Null(Find(gui, "f1/body"));
    }

    [Fact]
    public void ClickingAGroupHeadingFoldsAndUnfoldsIt()
    {
        using var harness = new FrameHarness(600, 400);
        var context = new FormRenderContext();
        var field = Field(new Settings(), nameof(Settings.Names));
        void Draw(Gui gui) => gui.FormField(field, "names", context);

        harness.Frame(Draw);
        var heading = FrameHarness.Center(Find(harness.Gui, "names/head/label")!);
        harness.Click(Draw, heading);
        Assert.Contains("names", context.Collapsed);

        harness.Click(Draw, heading);
        Assert.DoesNotContain("names", context.Collapsed);
    }

    [Fact]
    public void AddAndRemoveButtonsResizeTheCollectionOncePerClick()
    {
        using var harness = new FrameHarness(600, 400);
        var target = new Settings();
        var field = Field(target, nameof(Settings.Names));
        void Draw(Gui gui) => gui.FormField(field, "names");

        harness.Frame(Draw);
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "names/add")!));
        Assert.Equal(3, target.Names.Count);

        harness.Frame(Draw);
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "names/entry0/remove")!));
        Assert.Equal(["b", ""], target.Names);
    }

    [Fact]
    public void EditingANestedStructWritesItBackToItsOwner()
    {
        var target = new Settings();
        var notified = new List<object>();
        var drawers = new FormDrawers();
        using var _ = drawers.Add(typeof(int), new Writing(42));

        Render(new FormRenderContext { Drawers = drawers },
            Field(target, nameof(Settings.Range), new FormOptions { MutationNotifier = notified.Add }));

        Assert.Equal(42, target.Range.Low);
        Assert.Equal(42, target.Range.High);
        Assert.NotEmpty(notified);
    }

    [Fact]
    public void NestedFormsInheritReadOnly()
    {
        var target = new Settings();
        var drawers = new FormDrawers();
        using var _ = drawers.Add(static _ => true, new Writing(42));

        Render(new FormRenderContext { Drawers = drawers },
            Field(target, nameof(Settings.Inner), new FormOptions { ReadOnly = true }));

        Assert.Equal(0, target.Inner.Value);
    }

    [Fact]
    public void AttributeDecoratorsWrapByOrder()
    {
        var calls = new List<string>();
        var drawers = new FormDrawers();
        using var a = drawers.Add<RangeAttribute>(new Decorating("range", 1, calls));
        using var b = drawers.Add<TooltipAttribute>(new Decorating("tooltip", 0, calls));

        Render(new FormRenderContext { Drawers = drawers }, Field(new Settings(), nameof(Settings.Volume)));

        Assert.Equal(["tooltip", "range", "tooltip", "range"], calls);
    }
}
