using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>
/// Covers <c>[Range]</c>: the member-reference overloads, limits read live from the owner, writes clamped to them and
/// refused when they cannot be read, and the slider with a number field it is drawn with.
/// </summary>
public class RangeAttributeTests
{
    [Fact]
    public void GetterOverloadsKeepTheFixedSideAndNameTheOther()
    {
        var fixedRange = new RangeAttribute(1, 4);
        var maxGetter = new RangeAttribute(1, "High");
        var minGetter = new RangeAttribute("Low", 4);
        var both = new RangeAttribute("Low", "High");

        Assert.Equal((1f, 4f), (fixedRange.Min, fixedRange.Max));
        Assert.Null(fixedRange.MinGetter);
        Assert.Null(fixedRange.MaxGetter);
        Assert.Equal((1f, "High"), (maxGetter.Min, maxGetter.MaxGetter));
        Assert.Null(maxGetter.MinGetter);
        Assert.Equal(("Low", 4f), (minGetter.MinGetter, minGetter.Max));
        Assert.Null(minGetter.MaxGetter);
        Assert.Equal(("Low", "High"), (both.MinGetter, both.MaxGetter));
    }

    [Fact]
    public void WritesClampToTheLiveLimitsAndFollowTheMembers()
    {
        var model = new Model { Low = 2, HighValue = 8 };
        var field = Field(model, nameof(Model.Live));

        Assert.True(field.SetValue(20));
        Assert.Equal(8, model.Live);
        Assert.True(field.SetValue(-5));
        Assert.Equal(2, model.Live);

        model.HighValue = 12;
        Assert.True(field.SetValue(11));
        Assert.Equal(11, model.Live);
    }

    [Fact]
    public void FixedAndGetterSidesClampTogether()
    {
        var model = new Model { Low = 3, HighValue = 6 };

        var upper = Field(model, nameof(Model.OpenTop));
        upper.SetValue(99);
        Assert.Equal(6, model.OpenTop);

        var lower = Field(model, nameof(Model.OpenBottom));
        lower.SetValue(-9);
        Assert.Equal(3, model.OpenBottom);
    }

    [Fact]
    public void AnUnreadableLimitIsReportedAndRefusesWrites()
    {
        var model = new Model { Live = 5 };
        var failures = new List<FormFailure>();
        var field = Field(model, nameof(Model.Broken), new FormOptions { FailureReporter = failures.Add });

        Assert.False(field.SetValue(7));

        Assert.Equal(5, model.Broken);
        Assert.Contains(failures, static failure => failure.Exception.Message.Contains("'Missing'"));
    }

    [Fact]
    public void InvertedLimitsAreReportedAndRefuseWrites()
    {
        var model = new Model { Low = 9, HighValue = 3 };
        var failures = new List<FormFailure>();
        var field = Field(model, nameof(Model.Live), new FormOptions { FailureReporter = failures.Add });

        Assert.False(field.SetValue(5));

        Assert.Equal(5, model.Live);
        Assert.NotEmpty(failures);
    }

    [Fact]
    public void SharedFieldClampsForEachOwner()
    {
        var first = new Model { Low = 0, HighValue = 4 };
        var second = new Model { Low = 0, HighValue = 9 };
        var field = FormField.Combine([Field(first, nameof(Model.Live)), Field(second, nameof(Model.Live))]);

        field.SetValue(7);

        Assert.Equal(4, first.Live);
        Assert.Equal(7, second.Live);
    }

    [Fact]
    public void FixedRangeStillReportsItsBounds()
    {
        var field = Field(new Model(), nameof(Model.Fixed));

        Assert.Equal((0f, 10f), field.Range);
        Assert.True(field.TryCurrentRange(out var range));
        Assert.Equal((0d, 10d), range);
    }

    [Fact]
    public void NumericFieldDrawsASliderAndANumberField()
    {
        using var harness = new FrameHarness(600, 200);
        var model = new Model { Fixed = 2 };
        var field = Field(model, nameof(Model.Fixed));
        void Draw(Gui gui) => gui.FormField(field, "fixed");

        harness.Frame(Draw);
        var slider = Find(harness.Gui.RootNode!, "fixed/slider");
        Assert.NotNull(slider);
        Assert.NotNull(Find(harness.Gui.RootNode!, "fixed/num"));

        harness.Click(Draw, new Vector2(slider.Rect.X + slider.Rect.W - 1, slider.Rect.Center.Y));

        Assert.Equal(10, model.Fixed);
    }

    [Fact]
    public void SliderRangeFollowsTheMembersEachFrame()
    {
        using var harness = new FrameHarness(600, 200);
        var model = new Model { Low = 0, HighValue = 4, Live = 1 };
        var field = Field(model, nameof(Model.Live));
        void Draw(Gui gui) => gui.FormField(field, "live");
        harness.Frame(Draw);

        model.HighValue = 40;
        harness.Frame(Draw);
        var slider = Find(harness.Gui.RootNode!, "live/slider")!;
        harness.Click(Draw, new Vector2(slider.Rect.X + slider.Rect.W - 1, slider.Rect.Center.Y));

        Assert.Equal(40, model.Live);
    }

    [Fact]
    public void UnreadableLimitsDrawNoEditorAndReport()
    {
        using var harness = new FrameHarness(600, 200);
        var failures = new List<FormFailure>();
        var field = Field(new Model(), nameof(Model.Broken), new FormOptions { FailureReporter = failures.Add });
        void Draw(Gui gui) => gui.FormField(field, "broken");

        harness.Frame(Draw);

        Assert.Null(Find(harness.Gui.RootNode!, "broken/slider"));
        Assert.Null(Find(harness.Gui.RootNode!, "broken/num"));
        Assert.NotEmpty(failures);
    }

    [Fact]
    public void TypedValuesAreClampedToTheLiveRange()
    {
        using var harness = new FrameHarness(600, 200);
        var model = new Model { Fixed = 2 };
        var field = Field(model, nameof(Model.Fixed));
        void Draw(Gui gui) => gui.FormField(field, "fixed");
        harness.Frame(Draw);

        harness.Click(Draw, Find(harness.Gui.RootNode!, "fixed/num")!.Rect.Center);
        harness.Input.PressKey(KeyboardKey.LeftControl);
        harness.Input.PressKey(KeyboardKey.A);
        harness.Frame(Draw);
        harness.Input.ReleaseKey(KeyboardKey.A);
        harness.Input.ReleaseKey(KeyboardKey.LeftControl);
        harness.Input.TypeText("99");
        harness.Frame(Draw);
        harness.Input.PressKey(KeyboardKey.Enter);
        harness.Frame(Draw);

        Assert.Equal(10, model.Fixed);
    }

    static FormField Field(Model model, string name, FormOptions? options = null) =>
        FormField.ForMember(typeof(Model).GetProperty(name)!, model, options);

    static LayoutNode? Find(LayoutNode node, string id) => node.Id == id ? node
        : node.Children.Select(child => Find(child, id)).FirstOrDefault(static child => child is not null);

    sealed class Model
    {
        public int Low { get; set; }
        public int HighValue { get; set; } = 100;

        [Range(0, 10)] public int Fixed { get; set; } = 5;
        [Range(nameof(Low), nameof(HighValue))] public int Live { get; set; } = 5;
        [Range(nameof(Low), 100)] public int OpenBottom { get; set; } = 50;
        [Range(0, nameof(HighValue))] public int OpenTop { get; set; } = 1;
        [Range("Missing", 10)] public int Broken { get; set; } = 5;
    }
}
