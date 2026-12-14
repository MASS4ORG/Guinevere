using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class VectorRangeRenderingTests
{
    [Fact]
    public void SliderUpdatesBothSelectedVectorsWithoutCrossingEndpoints()
    {
        using var harness = new FrameHarness(600, 300);
        var first = new Settings { Amount = new Vector2(2, 8) };
        var second = new Settings { Amount = new Vector2(4, 9) };
        var notifications = new List<object>();
        var options = new FormOptions { MutationNotifier = notifications.Add };
        var member = typeof(Settings).GetProperty(nameof(Settings.Amount))!;
        var field = FormField.Combine([FormField.ForMember(member, first, options), FormField.ForMember(member, second, options)]);
        void Draw(Gui gui) => gui.FormField(field, "amount");

        harness.Frame(Draw);
        var minimum = Find(harness.Gui.RootNode!, "amount/minimum");
        var maximum = Find(harness.Gui.RootNode!, "amount/maximum");
        Assert.NotNull(minimum);
        Assert.NotNull(maximum);
        harness.Click(Draw, new Vector2(minimum.Rect.X + minimum.Rect.W - 3, minimum.Rect.Center.Y));
        Assert.InRange(first.Amount.X, 0, first.Amount.Y);
        Assert.InRange(second.Amount.X, 0, second.Amount.Y);
        Assert.Equal(8, first.Amount.Y);
        Assert.Equal(9, second.Amount.Y);
        harness.Click(Draw, new Vector2(maximum.Rect.X + maximum.Rect.W - 3, maximum.Rect.Center.Y));

        Assert.InRange(first.Amount.Y, 9.9f, 10f);
        Assert.Equal(first.Amount.Y, second.Amount.Y);
        Assert.NotEmpty(notifications);
    }

    static LayoutNode? Find(LayoutNode node, string id) =>
        node.Id == id ? node : node.Children.Select(child => Find(child, id)).FirstOrDefault(static child => child is not null);

    sealed class Settings
    {
        [MinMaxSlider(0, 10)]
        public Vector2 Amount { get; set; }
    }
}
