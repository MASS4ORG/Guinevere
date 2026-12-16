using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class TitleDrawerTests
{
    [Fact]
    public void TitleAndSubtitleResolveMembersThenTranslate()
    {
        var translated = new List<string>();
        var context = new FormRenderContext { Translate = text => { translated.Add(text); return text; } };

        Render(context, nameof(Model.Dynamic));

        Assert.Contains("Live title", translated);
        Assert.Contains("Live subtitle", translated);
    }

    [Theory]
    [InlineData(nameof(Model.Left))]
    [InlineData(nameof(Model.Centered))]
    [InlineData(nameof(Model.Right))]
    public void AlignmentPlacesTheTitleText(string member)
    {
        var gui = Render(new FormRenderContext(), member);
        var line = Find(gui, "f0/title/text")!;
        var text = Walk(line).Skip(1).First();

        switch (member)
        {
            case nameof(Model.Left):
                Assert.Equal(line.Rect.X, text.Rect.X, 0.5f);
                break;
            case nameof(Model.Centered):
                Assert.Equal(line.Rect.X + (line.Rect.W - text.Rect.W) / 2f, text.Rect.X, 1f);
                break;
            default:
                Assert.Equal(line.Rect.X + line.Rect.W, text.Rect.X + text.Rect.W, 1f);
                break;
        }
    }

    [Fact]
    public void SplitPutsTheSubtitleOnTheTitleLineAtTheRightEdge()
    {
        var gui = Render(new FormRenderContext(), nameof(Model.Split));
        var line = Find(gui, "f0/title/text")!;
        var subtitle = Find(gui, "f0/title/subtitle")!;

        Assert.Equal(line.Rect.Y, subtitle.Rect.Y, 0.5f);
        Assert.Equal(line.Rect.X + line.Rect.W, subtitle.Rect.X + subtitle.Rect.W, 1f);
        Assert.True(subtitle.Rect.X > line.Rect.X + line.Rect.W / 2f);
    }

    [Fact]
    public void OdinConstructorOrderSetsAlignmentAndKeepsTheClassicOne()
    {
        var odin = new TitleAttribute("a", "b", TitleAlignments.Right, horizontalLine: false, bold: false);
        var classic = new TitleAttribute("a", "b", false, false);

        Assert.Equal((TitleAlignments.Right, false, false), (odin.TitleAlignment, odin.HorizontalLine, odin.Bold));
        Assert.Equal((TitleAlignments.Left, false, false),
            (classic.TitleAlignment, classic.HorizontalLine, classic.Bold));
    }

    static Gui Render(FormRenderContext context, string member)
    {
        var field = FormField.ForMember(typeof(Model).GetProperty(member)!, new Model());
        var harness = new FrameHarness(800, 600);
        harness.Frame(gui =>
        {
            using (gui.Node(-1, -1, "root").ExpandWidth().Direction(Axis.Vertical).Enter())
            {
                gui.FormField(field, "f0", context);
            }
        });
        return harness.Gui;
    }

    static LayoutNode? Find(Gui gui, string id) => Walk(gui.RootNode!).FirstOrDefault(node => node.Id == id);

    static IEnumerable<LayoutNode> Walk(LayoutNode node) => node.Children.SelectMany(Walk).Prepend(node);

    sealed class Model
    {
        public string Heading => "Live title";
        public string Caption => "Live subtitle";
        [Title("$Heading", "$Caption")] public int Dynamic { get; set; }
        [Title("Left", null, TitleAlignments.Left)] public int Left { get; set; }
        [Title("Centered", null, TitleAlignments.Centered)] public int Centered { get; set; }
        [Title("Right", null, TitleAlignments.Right)] public int Right { get; set; }
        [Title("Split", "Side", TitleAlignments.Split)] public int Split { get; set; }
    }
}
