using Autoformers;
using Guinevere.Tests.Mocks;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>
/// Covers <c>[ProgressBar]</c> as the field's editor: clicking and dragging write the value, a read-only field only
/// shows it, and the colors, height, segments and label come from the attribute and its member getters.
/// </summary>
public class ProgressBarEditorTests
{
    static readonly SKColor Red = new(255, 0, 0);
    static readonly SKColor Blue = new(0, 0, 255);

    [Fact]
    public void ClickingTheBarWritesTheValueUnderThePointer()
    {
        using var harness = new FrameHarness(600, 200);
        var model = new Model();
        var notifications = new List<object>();
        var field = Field(model, nameof(Model.Count), new FormOptions { MutationNotifier = notifications.Add });
        void Draw(Gui gui) => gui.FormField(field, "bar");
        harness.Frame(Draw);
        var bar = Bar(harness);

        harness.Click(Draw, new Vector2(bar.Rect.X + bar.Rect.W * 0.5f, bar.Rect.Center.Y));

        Assert.Equal(50, model.Count);
        Assert.Single(notifications);
    }

    [Fact]
    public void DraggingFollowsThePointerOffTheBarUntilRelease()
    {
        using var harness = new FrameHarness(600, 200);
        var model = new Model();
        var field = Field(model, nameof(Model.Count));
        void Draw(Gui gui) => gui.FormField(field, "bar");
        harness.Frame(Draw);
        var bar = Bar(harness);

        harness.Input.MoveTo(new Vector2(bar.Rect.X + bar.Rect.W * 0.25f, bar.Rect.Center.Y));
        harness.Input.PressButton();
        harness.Frame(Draw);
        Assert.Equal(25, model.Count);
        harness.Input.MoveTo(new Vector2(5000, 190));
        harness.Frame(Draw);
        Assert.Equal(100, model.Count);
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        harness.Input.MoveTo(new Vector2(bar.Rect.X + 2, bar.Rect.Center.Y));
        harness.Frame(Draw);

        Assert.Equal(100, model.Count);
    }

    [Fact]
    public void FloatValuesFollowThePointerContinuously()
    {
        using var harness = new FrameHarness(600, 200);
        var model = new Model();
        var field = Field(model, nameof(Model.Ratio));
        void Draw(Gui gui) => gui.FormField(field, "bar");
        harness.Frame(Draw);
        var bar = Bar(harness);

        harness.Click(Draw, new Vector2(bar.Rect.X + bar.Rect.W * 0.3f, bar.Rect.Center.Y));

        Assert.Equal(0.3, model.Ratio, 2);
    }

    [Fact]
    public void ReadOnlyFieldsShowTheBarAndIgnoreThePointer()
    {
        using var harness = new FrameHarness(600, 200);
        var model = new Model { Count = 10 };
        var field = Field(model, nameof(Model.Count), new FormOptions { ReadOnly = true });
        void Draw(Gui gui) => gui.FormField(field, "bar");
        harness.Frame(Draw);
        var bar = Bar(harness);

        harness.Click(Draw, new Vector2(bar.Rect.X + bar.Rect.W * 0.9f, bar.Rect.Center.Y));

        Assert.Equal(10, model.Count);
    }

    [Fact]
    public void DefaultColorAndHeightFollowTheAttribute()
    {
        using var harness = new FrameHarness(600, 200);
        var model = new Model { Plain = 100 };
        var field = Field(model, nameof(Model.Plain));
        harness.Frame(gui => gui.FormField(field, "bar"));
        var bar = Bar(harness);

        Assert.Equal(12f, bar.Rect.H);
        using var image = harness.Snapshot();
        using var pixels = SKBitmap.FromImage(image);
        Assert.Equal(new SKColor(38, 120, 189), pixels.GetPixel((int)(bar.Rect.X + bar.Rect.W / 2), (int)bar.Rect.Center.Y));
    }

    [Fact]
    public void ColorGettersTakeTheValueAndReadOncePerFrame()
    {
        using var harness = new FrameHarness(600, 200);
        var model = new Model { Colored = 75 };
        var field = Field(model, nameof(Model.Colored));
        harness.Frame(gui => gui.FormField(field, "bar"));
        var bar = Bar(harness);
        var (left, right) = ((int)(bar.Rect.X + bar.Rect.W * 0.25f), (int)(bar.Rect.X + bar.Rect.W * 0.9f));
        var y = (int)bar.Rect.Center.Y;

        using var image = harness.Snapshot();
        using var pixels = SKBitmap.FromImage(image);
        Assert.Equal(Red, pixels.GetPixel(left, y));
        Assert.Equal(Blue, pixels.GetPixel(right, y));
        Assert.Equal(1, model.ColorReads);
        Assert.Equal(1, model.BackgroundReads);
    }

    [Fact]
    public void SegmentedBarsFillWholeUnits()
    {
        using var harness = new FrameHarness(600, 200);
        var model = new Model { Segments = 2 };
        var field = Field(model, nameof(Model.Segments));
        harness.Frame(gui => gui.FormField(field, "bar"));
        var bar = Bar(harness);
        var step = bar.Rect.W / 5f;
        var y = (int)bar.Rect.Center.Y;

        using var image = harness.Snapshot();
        using var pixels = SKBitmap.FromImage(image);
        Assert.Equal(Red, pixels.GetPixel((int)(bar.Rect.X + step * 1.5f), y));
        Assert.Equal(Blue, pixels.GetPixel((int)(bar.Rect.X + step * 2.5f), y));
        Assert.Equal(Blue, pixels.GetPixel((int)(bar.Rect.X + step * 4.5f), y));
        Assert.NotEqual(Red, pixels.GetPixel((int)(bar.Rect.X + step * 2f - 0.5f), y));
    }

    [Fact]
    public void LabelSitsWhereTheAlignmentSaysAndCanBeHidden()
    {
        using var harness = new FrameHarness(600, 200);
        var model = new Model();
        foreach (var (name, expected) in new[] { (nameof(Model.LeftLabel), 0f), (nameof(Model.RightLabel), 1f) })
        {
            var field = Field(model, name);
            harness.Frame(gui => gui.FormField(field, name));
            var bar = Find(harness.Gui.RootNode!, $"{name}/progress/bar")!;
            var label = Assert.Single(bar.Children);
            var edge = expected < 0.5f ? label.Rect.X - bar.Rect.X : bar.Rect.X + bar.Rect.W - (label.Rect.X + label.Rect.W);
            Assert.InRange(edge, -1f, 2f);
        }

        var hidden = Field(model, nameof(Model.NoLabel));
        harness.Frame(gui => gui.FormField(hidden, "nolabel"));
        Assert.Empty(Find(harness.Gui.RootNode!, "nolabel/progress/bar")!.Children);
    }

    [Fact]
    public void MembersMayTakeTheValueAndReturnText()
    {
        var model = new Model { Count = 7 };
        var field = Field(model, nameof(Model.Count));

        Assert.True(PresentationMember.TryReadWith(field, nameof(Model.Describe), 7d, out var text));
        Assert.Equal("7 of 100", text);
        Assert.True(PresentationMember.TryReadWith(field, nameof(Model.Count), 7d, out var plain));
        Assert.Equal(7, plain);
    }

    [Fact]
    public void BrokenGettersAreReportedAndTheBarStillDraws()
    {
        using var harness = new FrameHarness(600, 200);
        var failures = new List<FormFailure>();
        var field = Field(new Model(), nameof(Model.Broken), new FormOptions { FailureReporter = failures.Add });

        harness.Frame(gui => gui.FormField(field, "bar"));

        Assert.NotNull(Find(harness.Gui.RootNode!, "bar/progress/bar"));
        Assert.Contains(failures, static failure => failure.Exception.Message.Contains("'Nope'"));
    }

    [Fact]
    public void InvalidBoundsFallBackToTheValueSummary()
    {
        using var harness = new FrameHarness(600, 200);
        var failures = new List<FormFailure>();
        var field = Field(new Model(), nameof(Model.Inverted), new FormOptions { FailureReporter = failures.Add });

        harness.Frame(gui => gui.FormField(field, "bar"));

        Assert.Null(Find(harness.Gui.RootNode!, "bar/progress/bar"));
        Assert.NotEmpty(failures);
    }

    [Fact]
    public void ANonNumericMemberKeepsItsEditorAndReports()
    {
        using var harness = new FrameHarness(600, 200);
        var failures = new List<FormFailure>();
        var field = Field(new Model(), nameof(Model.Name), new FormOptions { FailureReporter = failures.Add });

        harness.Frame(gui => gui.FormField(field, "bar"));

        Assert.NotNull(Find(harness.Gui.RootNode!, "bar/text"));
        Assert.Single(failures);
    }

    static LayoutNode Bar(FrameHarness harness) => Find(harness.Gui.RootNode!, "bar/progress/bar")!;

    static FormField Field(Model model, string name, FormOptions? options = null) =>
        FormField.ForMember(typeof(Model).GetProperty(name)!, model, options);

    static LayoutNode? Find(LayoutNode node, string id) => node.Id == id ? node
        : node.Children.Select(child => Find(child, id)).FirstOrDefault(static child => child is not null);

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Model
    {
        public int ColorReads;
        public int BackgroundReads;

        [ProgressBar(0, 100, DrawValueLabel = false)] public int Count { get; set; }
        [ProgressBar(0, 1, DrawValueLabel = false)] public double Ratio { get; set; }
        [ProgressBar(0, 100, DrawValueLabel = false)] public int Plain { get; set; }

        [ProgressBar(0, 100, DrawValueLabel = false, ColorGetter = nameof(Tint),
            BackgroundColorGetter = nameof(Backdrop))]
        public int Colored { get; set; }

        [ProgressBar(0, 5, 1f, 0f, 0f, Segmented = true, DrawValueLabel = false,
            BackgroundColorGetter = nameof(Backdrop))]
        public int Segments { get; set; }

        [ProgressBar(0, 100, ValueLabelAlignment = ProgressBarAlignment.Left)] public int LeftLabel { get; set; } = 50;
        [ProgressBar(0, 100, ValueLabelAlignment = ProgressBarAlignment.Right)] public int RightLabel { get; set; } = 50;
        [ProgressBar(0, 100, DrawValueLabel = false)] public int NoLabel { get; set; } = 50;
        [ProgressBar(0, 100, ColorGetter = "Nope")] public int Broken { get; set; } = 50;
        [ProgressBar(10, 10)] public int Inverted { get; set; } = 5;
        [ProgressBar(0, 100)] public string Name { get; set; } = "name";

        public string Describe(double value) => $"{value:0} of 100";

        // A tint that depends on the value shows the getter received it: blue up to 50, red above.
        public Color Tint(double value)
        {
            ColorReads++;
            return value > 50 ? Color.FromArgb(255, 255, 0, 0) : Color.FromArgb(255, 0, 0, 255);
        }

        public Color Backdrop()
        {
            BackgroundReads++;
            return Color.FromArgb(255, 0, 0, 255);
        }
    }
}
