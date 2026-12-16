using Autoformers;
using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Autoformers;

public partial class FormRendererTests
{
    /// <summary>Common color channels and mixed toggles remain independently editable.</summary>
    [Fact]
    public void MixedColorsAndBooleansRenderAndEditTogether()
    {
        using var harness = new FrameHarness(600, 400);
        var first = new Settings { Tint = Color.FromArgb(10, 20, 30, 40), Enabled = true };
        var second = new Settings { Tint = Color.FromArgb(50, 60, 70, 80), Enabled = false };
        var color = FormField.Combine([Field(first, nameof(Settings.Tint)), Field(second, nameof(Settings.Tint))]);
        var enabled = FormField.Combine([Field(first, nameof(Settings.Enabled)), Field(second, nameof(Settings.Enabled))]);
        void Draw(Gui gui)
        {
            using (gui.Node(-1, -1, "root").ExpandWidth().Direction(Axis.Vertical).Enter())
            {
                gui.FormField(color, "color");
                gui.FormField(enabled, "enabled");
            }
        }
        harness.Frame(Draw);
        Assert.True(color.HasMixedValue);
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "enabled/editor")!.Children[0]));
        harness.Frame(Draw);
        Assert.True(first.Enabled);
        Assert.True(second.Enabled);
        Assert.False(enabled.HasMixedValue);
        Assert.Equal(Color.FromArgb(10, 20, 30, 40), first.Tint);
        Assert.Equal(Color.FromArgb(50, 60, 70, 80), second.Tint);
    }

    [Fact]
    public void ClickingABoolWritesAndNotifiesOnce()
    {
        using var harness = new FrameHarness(600, 400);
        var target = new Settings();
        var notified = new List<object>();
        var field = Field(target, nameof(Settings.Enabled), new FormOptions { MutationNotifier = notified.Add });
        void Draw(Gui gui) => gui.FormField(field, "enabled");

        harness.Frame(Draw);
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "enabled/editor")!.Children[0]));

        Assert.True(target.Enabled);
        Assert.Single(notified);
    }

    [Fact]
    public void InlineButtonRunsBesideItsFieldAndNotifiesOnce()
    {
        using var harness = new FrameHarness(600, 400);
        var target = new InlineActionSettings();
        var notified = new List<object>();
        var field = Field(target, nameof(InlineActionSettings.Count), new FormOptions { MutationNotifier = notified.Add });
        void Draw(Gui gui) => gui.FormField(field, "count");

        harness.Frame(Draw);
        Assert.NotNull(Find(harness.Gui, "count/inline0"));
        Assert.Equal("+", field.InlineButtons[0].Icon);
        Assert.NotNull(Find(harness.Gui, "count/inline1"));
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "count/inline0")!));

        Assert.Equal(1, target.Resets);
        Assert.Single(notified);
    }

    [Fact]
    public void InlineButtonInvokesEachSelectedOwner()
    {
        var first = new InlineActionSettings();
        var second = new InlineActionSettings();
        var notified = new List<object>();
        var options = new FormOptions { MutationNotifier = notified.Add };
        var field = FormField.Combine([
            Field(first, nameof(InlineActionSettings.Count), options),
            Field(second, nameof(InlineActionSettings.Count), options),
        ]);

        field.InlineButtons[0].Invoke();

        Assert.Equal(1, first.Resets);
        Assert.Equal(1, second.Resets);
        Assert.Equal([first, second], notified);
    }

    [Fact]
    public void ReadOnlyInlineButtonDoesNotInvoke()
    {
        using var harness = new FrameHarness(600, 400);
        var target = new InlineActionSettings();
        var field = Field(target, nameof(InlineActionSettings.Locked), new FormOptions { ReadOnly = true });
        void Draw(Gui gui) => gui.FormField(field, "locked");

        harness.Frame(Draw);
        var button = Find(harness.Gui, "locked/inline0");
        Assert.NotNull(button);
        harness.Click(Draw, FrameHarness.Center(button!));

        Assert.Equal(0, target.Resets);
    }

    [Fact]
    public void WritableTypeDrawerRunsBeforePredicateDrawer()
    {
        var (typed, predicate) = (new Recording(), new Recording());
        var drawers = new FormDrawers();
        using var a = drawers.Add(typeof(int), typed);
        using var b = drawers.Add(static _ => true, predicate);

        Render(new FormRenderContext { Drawers = drawers }, Field(new Settings(), nameof(Settings.Count)));

        Assert.NotEmpty(typed.Drawn);
        Assert.Empty(predicate.Drawn);
    }

    [Fact]
    public void ReadOnlyFieldSkipsTypeDrawerForPredicateDrawer()
    {
        var (typed, predicate) = (new Recording(), new Recording());
        var drawers = new FormDrawers();
        using var a = drawers.Add(typeof(int), typed);
        using var b = drawers.Add(static _ => true, predicate);

        Render(new FormRenderContext { Drawers = drawers }, Field(new Settings(), nameof(Settings.Locked)));

        Assert.Empty(typed.Drawn);
        Assert.NotEmpty(predicate.Drawn);
    }
}
