using Autoformers;
using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Autoformers;

public partial class FormRendererTests
{
    [Fact]
    public void PropertySpaceAddsStableBeforeAndAfterLayoutNodes()
    {
        using var harness = new FrameHarness(600, 400);
        var target = new SpacedSettings();
        var field = Field(target, nameof(SpacedSettings.First));
        void Draw(Gui gui) => gui.FormField(field, "first");

        harness.Frame(Draw);

        var before = Find(harness.Gui, "first/space/before");
        var row = Find(harness.Gui, "first");
        var after = Find(harness.Gui, "first/space/after");
        Assert.NotNull(before);
        Assert.NotNull(row);
        Assert.NotNull(after);
        Assert.Equal(11f, before.Rect.H);
        Assert.Equal(7f, after.Rect.H);
        Assert.True(row.Rect.Y > before.Rect.Y);
    }

    [Fact]
    public void NegativePropertySpaceReducesTheOccupiedHeight()
    {
        using var harness = new FrameHarness(600, 400);
        var field = Field(new SpacedSettings(), nameof(SpacedSettings.Overlap));

        harness.Frame(gui => gui.FormField(field, "overlap"));

        var wrapper = Find(harness.Gui, "overlap/space")!;
        Assert.True(wrapper.OuterRect.H < wrapper.Rect.H);
    }

    [Fact]
    public void IndentMovesTheFieldRight()
    {
        using var harness = new FrameHarness(600, 400);
        var field = Field(new SpacedSettings(), nameof(SpacedSettings.Indented));

        harness.Frame(gui => gui.FormField(field, "indented"));

        var wrapper = Find(harness.Gui, "indented/indent")!;
        Assert.True(wrapper.Rect.X > wrapper.OuterRect.X);
    }

    [Fact]
    public void InfoBoxDrawsWrappedCalloutAboveItsField()
    {
        using var harness = new FrameHarness(600, 400);
        var field = Field(new SpacedSettings(), nameof(SpacedSettings.Advised));
        void Draw(Gui gui) => gui.FormField(field, "advised");

        harness.Frame(Draw);

        var message = Find(harness.Gui, "advised/info/message");
        var text = Find(harness.Gui, "advised/info/text");
        var row = Find(harness.Gui, "advised");
        Assert.NotNull(message);
        Assert.NotNull(text);
        Assert.NotNull(row);
        Assert.True(message.Rect.Y < row.Rect.Y);
        Assert.True(message.Rect.H > 0f);
    }

    [Fact]
    public void EditorOnlyUsesTypeDrawerThenBuiltinFallback()
    {
        var drawers = new FormDrawers();
        var typed = new Recording();
        using var _ = drawers.Add(typeof(int), typed);
        var target = new Settings();
        var translated = new List<string>();
        var context = new FormRenderContext { Drawers = drawers, Translate = label => { translated.Add(label); return label; } };

        var gui = Render(context, editorOnly: true, Field(target, nameof(Settings.Count)),
            Field(target, nameof(Settings.Mode)), Field(target, nameof(Settings.Locked)));

        Assert.NotEmpty(typed.ValuesDrawn);
        Assert.NotEmpty(Find(gui, "root")!.Children);
        Assert.Contains("Fast Mode", translated);
    }

    [Fact]
    public void ModifiedFieldsDrawTheirRows()
    {
        var target = new Settings();
        var gui = Render(new FormRenderContext { IsModified = static _ => true }, Field(target, nameof(Settings.Count)),
            Field(target, nameof(Settings.Names)), Field(target, nameof(Settings.Inner)));

        Assert.NotNull(Find(gui, "f0/label"));
    }

    [Fact]
    public void FormDrawsSectionsWithSwitchFieldsAndButtons()
    {
        using var harness = new FrameHarness(600, 600);
        var target = new Settings();
        var section = FormBuilder.Section(target, "Settings");
        var model = new FormModel(target,
            [section with { EnabledField = section.Fields.Single(f => f.Name == nameof(Settings.Enabled)) }]);
        void Draw(Gui gui) => gui.Form(model, "form");

        harness.Frame(Draw);
        Assert.Equal(2, Find(harness.Gui, "form/s0/head")!.Children.Count);
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "form/s0/bReset")!));

        Assert.Equal(1, target.Resets);
    }

    [Fact]
    public void SummaryPrefersNameAndReportsThrowingGetters()
    {
        var failures = new List<FormFailure>();
        var field = Field(new Settings(), nameof(Settings.Inner), new FormOptions { FailureReporter = failures.Add });

        Assert.Equal("named", FormRenderer.Summary(field, new Named { Name = "named" }));
        Assert.Equal("Inner", FormRenderer.Summary(field, new Named()));
        Assert.Equal("Inner", FormRenderer.Summary(field, new Broken()));
        Assert.Equal(FormFailureKind.Read, Assert.Single(failures).Kind);
    }
}
