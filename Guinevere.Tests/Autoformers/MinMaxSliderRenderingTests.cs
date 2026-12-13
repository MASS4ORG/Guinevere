using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class MinMaxSliderRenderingTests
{
    /// <summary>Range values reject inverted endpoints.</summary>
    [Fact]
    public void NumericRangeRequiresOrderedEndpoints()
    {
        Assert.Throws<ArgumentOutOfRangeException>(static () => new NumericRange<float>(4f, 3f));
    }

    /// <summary>Delayed edits do not mutate the field until the text input submits.</summary>
    [Fact]
    public void DelayedTextCommitsOnEnter()
    {
        using var harness = new FrameHarness(600, 300);
        var target = new Settings();
        var notifications = new List<object>();
        var field = FormField.ForMember(typeof(Settings).GetProperty(nameof(Settings.Name))!, target,
            new FormOptions { MutationNotifier = notifications.Add });
        void Draw(Gui gui) => gui.FormField(field, "name");

        harness.Frame(Draw);
        harness.Click(Draw, Find(harness.Gui.RootNode!, "name/text")!.Rect.Center);
        harness.Input.TypeText("changed");
        harness.Frame(Draw);
        Assert.Equal(string.Empty, target.Name);
        Assert.Empty(notifications);

        harness.Input.PressKey(KeyboardKey.Enter);
        harness.Frame(Draw);

        Assert.Equal("changed", target.Name);
        Assert.Single(notifications);
    }

    [Fact]
    public void DelayedTextAreaCommitsOnControlEnter()
    {
        using var harness = new FrameHarness(600, 500);
        var target = new Settings();
        var field = FormField.ForMember(typeof(Settings).GetProperty(nameof(Settings.Description))!, target);
        void Draw(Gui gui) => gui.FormField(field, "description");

        harness.Frame(Draw);
        harness.Click(Draw, Find(harness.Gui.RootNode!, "description/text")!.Rect.Center);
        harness.Input.TypeText("updated");
        harness.Frame(Draw);
        Assert.Empty(target.Description);

        harness.Input.PressKey(KeyboardKey.LeftControl);
        harness.Input.PressKey(KeyboardKey.Enter);
        harness.Frame(Draw);

        Assert.Equal("updated", target.Description);
        harness.Input.ReleaseKey(KeyboardKey.Enter);
        harness.Input.ReleaseKey(KeyboardKey.LeftControl);
    }

    [Fact]
    public void DelayedNumberCommitsOnEnterAndRespectsNumericBounds()
    {
        using var harness = new FrameHarness(600, 300);
        var target = new Settings { Count = 2 };
        var field = FormField.ForMember(typeof(Settings).GetProperty(nameof(Settings.Count))!, target);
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
        Assert.Equal(2, target.Count);

        harness.Input.PressKey(KeyboardKey.Enter);
        harness.Frame(Draw);

        Assert.Equal(7, target.Count);
    }

    /// <summary>Both endpoint sliders preserve order and write through the normal multi-field mutation path.</summary>
    [Fact]
    public void BoundedRangeSlidersUpdateEverySelectedValueInOrder()
    {
        using var harness = new FrameHarness(600, 300);
        var first = new Settings { Amount = new NumericRange<float>(2f, 8f) };
        var second = new Settings { Amount = new NumericRange<float>(4f, 9f) };
        var notifications = new List<object>();
        var options = new FormOptions { MutationNotifier = notifications.Add };
        var field = FormField.Combine([Field(first, options), Field(second, options)]);
        void Draw(Gui gui) => gui.FormField(field, "amount");

        harness.Frame(Draw);
        var minimum = Find(harness.Gui.RootNode!, "amount/minimum");
        var maximum = Find(harness.Gui.RootNode!, "amount/maximum");
        Assert.NotNull(minimum);
        Assert.NotNull(maximum);
        harness.Click(Draw, new Vector2(minimum.Rect.X + minimum.Rect.W - 3f, minimum.Rect.Center.Y));
        Assert.InRange(first.Amount.Minimum, 0f, first.Amount.Maximum);
        Assert.InRange(second.Amount.Minimum, 0f, second.Amount.Maximum);
        Assert.Equal(8f, first.Amount.Maximum);
        Assert.Equal(9f, second.Amount.Maximum);
        harness.Click(Draw, new Vector2(maximum.Rect.X + maximum.Rect.W - 3f, maximum.Rect.Center.Y));

        Assert.Equal(10f, first.Amount.Maximum);
        Assert.Equal(10f, second.Amount.Maximum);
        Assert.InRange(first.Amount.Minimum, 0f, 10f);
        Assert.InRange(second.Amount.Minimum, 0f, 10f);
        Assert.NotEmpty(notifications);
    }

    static FormField Field(Settings target, FormOptions options) =>
        FormField.ForMember(typeof(Settings).GetProperty(nameof(Settings.Amount))!, target, options);

    static LayoutNode? Find(LayoutNode node, string id) =>
        node.Id == id ? node : node.Children.Select(child => Find(child, id)).FirstOrDefault(static child => child is not null);

    sealed class Settings
    {
        [Delayed]
        public string Name { get; set; } = string.Empty;

        [MinMaxSlider(0f, 10f)]
        public NumericRange<float> Amount { get; set; } = new(2f, 8f);

        [Delayed, Range(0, 10)]
        public int Count { get; set; }

        [Delayed, TextArea]
        public string Description { get; set; } = string.Empty;
    }
}
