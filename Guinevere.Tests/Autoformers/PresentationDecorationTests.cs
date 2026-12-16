using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>Stacked callouts, icons, indent levels, translated presentation texts and decorated buttons.</summary>
public class PresentationDecorationTests
{
    [Fact]
    public void StackedInfoBoxesAllDrawInDeclarationOrder()
    {
        var gui = RenderField(nameof(Model.Stacked));

        var first = Find(gui, "f0/info/message")!;
        var second = Find(gui, "f0~1/info/message")!;
        Assert.True(second.Rect.Y > first.Rect.Y);
    }

    [Fact]
    public void InfoBoxHasADefaultGlyphPerSeverityAndNoneForPlainOrEmptyIcon()
    {
        Assert.Equal(WidgetIcons.CircleInfo, InfoBoxDrawer.DefaultIcon(new InfoBoxAttribute("a")));
        Assert.Equal(WidgetIcons.TriangleExclamation,
            InfoBoxDrawer.DefaultIcon(new InfoBoxAttribute("a", InfoBoxType.Warning)));
        Assert.Equal(WidgetIcons.CircleXmark, InfoBoxDrawer.DefaultIcon(new InfoBoxAttribute("a", InfoBoxType.Error)));
        Assert.Null(InfoBoxDrawer.DefaultIcon(new InfoBoxAttribute("a", InfoBoxType.None)));
        Assert.Equal("", InfoBoxDrawer.DefaultIcon(new InfoBoxAttribute("a") { Icon = "" }));

        Assert.NotNull(Find(RenderField(nameof(Model.Stacked)), "f0/info/icon"));
        Assert.Null(Find(RenderField(nameof(Model.Plain)), "f0/info/icon"));
        Assert.Null(Find(RenderField(nameof(Model.NoIcon)), "f0/info/icon"));
    }

    [Fact]
    public void InfoBoxVisibleIfOverloadTakesAMemberName()
    {
        var info = new InfoBoxAttribute("text", nameof(Model.Flag));

        Assert.Equal((InfoBoxType.Info, nameof(Model.Flag)), (info.Type, info.VisibleIfMemberName));
        Assert.Null(Find(RenderField(nameof(Model.Conditional)), "f0/info"));
    }

    [Fact]
    public void InvalidIconColorIsReportedAndTheBoxStillDraws()
    {
        var failures = new List<FormFailure>();
        var gui = RenderField(nameof(Model.BadColor), failures);

        Assert.NotNull(Find(gui, "f0/info/icon"));
        Assert.Contains(failures, static failure => failure.Exception.Message.Contains("not-a-color"));
    }

    [Fact]
    public void IconColorParsesLikeGuiColor()
    {
        Assert.True(GuiColorAttribute.TryParseColor("#FF0000", out var red));
        Assert.Equal((1f, 0f, 0f, 1f), red);
        Assert.True(GuiColorAttribute.TryParseColor("RGBA(0, 0, 1, 0.5)", out var blue));
        Assert.Equal((0f, 0f, 1f, 0.5f), blue);
        Assert.False(GuiColorAttribute.TryParseColor("nope", out _));
    }

    [Theory]
    [InlineData(nameof(Model.IndentOne), 1)]
    [InlineData(nameof(Model.IndentTwo), 2)]
    [InlineData(nameof(Model.IndentBack), 0)]
    public void IndentLevelsAreStyleWidthsAndNeverGoNegative(string member, int levels)
    {
        var wrapper = Find(RenderField(member), "f0/indent")!;

        Assert.Equal(levels * FormIndent.Default, wrapper.Rect.X - wrapper.OuterRect.X, 0.5f);
    }

    [Fact]
    public void LabelAndSuffixIconsAreDrawn()
    {
        var gui = RenderField(nameof(Model.Iconic));

        Assert.NotNull(Find(gui, "f0/line"));
        Assert.NotNull(Find(gui, "f0/suffix"));
    }

    [Fact]
    public void IconOnlySuffixIsAllowedButNeedsTextOrIcon()
    {
        Assert.Equal("", new SuffixLabelAttribute("", "").Text);
        Assert.Throws<ArgumentException>(static () => new SuffixLabelAttribute("", ""));
        Assert.Throws<ArgumentException>(static () => new SuffixLabelAttribute(" "));
    }

    [Fact]
    public void TooltipDecoratorAndSuffixResolveMembersThenTranslate()
    {
        var translated = new List<string>();
        var context = new FormRenderContext { Translate = text => { translated.Add(text); return text; } };

        RenderField(nameof(Model.Dynamic), context: context);

        Assert.Contains("live tip", translated);
        Assert.Contains("live help", translated);
        Assert.Contains("live unit", translated);
    }

    [Fact]
    public void DynamicLabelMetadataFallsBackToTheMemberName()
    {
        Assert.Equal("Dynamic Label", MemberMetadata.For(typeof(Model).GetProperty(nameof(Model.DynamicLabel))!).Label);
        Assert.Equal("Nice text", MemberMetadata.For(typeof(Model).GetProperty(nameof(Model.Nice))!).Label);
    }

    [Fact]
    public void ButtonsAreDecoratedWithTitleInfoBoxesAndSpace()
    {
        var form = FormBuilder.Build(new Model());
        var button = Assert.Single(form.Sections[0].Buttons);
        Assert.Equal(4, button.Decorators.Count);

        var harness = new FrameHarness(800, 800);
        harness.Frame(gui => gui.Form(form, "form"));
        var gui = harness.Gui;
        var title = Find(gui, "form/s0/bRun/title/text")!;
        var first = Find(gui, "form/s0/bRun/info/message")!;
        var second = Find(gui, "form/s0/bRun~1/info/message")!;
        var body = Find(gui, "form/s0/bRun/space/before");

        Assert.NotNull(body);
        Assert.True(title.Rect.Y < first.Rect.Y);
        Assert.True(first.Rect.Y < second.Rect.Y);
        Assert.True(second.Rect.Y < Walk(gui.RootNode!).First(node => node.Id == "form/s0/bRun").Rect.Y);
    }

    static Gui RenderField(string member, List<FormFailure>? failures = null, FormRenderContext? context = null)
    {
        var options = failures is null ? null : new FormOptions { FailureReporter = failures.Add };
        var field = FormField.ForMember(typeof(Model).GetProperty(member)!, new Model(), options);
        var harness = new FrameHarness(800, 800);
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
        public bool Flag { get; set; }
        public string Tip => "live tip";
        public string Help => "live help";
        public string Unit => "live unit";

        [InfoBox("First"), InfoBox("Second", InfoBoxType.Warning)] public int Stacked { get; set; }
        [InfoBox("Plain", InfoBoxType.None)] public int Plain { get; set; }
        [InfoBox("Bare", Icon = "")] public int NoIcon { get; set; }
        [InfoBox("Hidden", nameof(Flag))] public int Conditional { get; set; }
        [InfoBox("Bad", IconColor = "not-a-color")] public int BadColor { get; set; }
        [Indent] public int IndentOne { get; set; }
        [Indent(2)] public int IndentTwo { get; set; }
        [Indent(-1)] public int IndentBack { get; set; }
        [LabelText("Named", Icon = "", IconColor = "#FF0000"), SuffixLabel("kg", "")]
        public int Iconic { get; set; }
        [Tooltip("$Tip"), Decorator("$Help"), SuffixLabel("$Unit")] public int Dynamic { get; set; }
        [LabelText("$Unit")] public int DynamicLabel { get; set; }
        [LabelText("nice text", true)] public int Nice { get; set; }

        [Title("Actions"), PropertySpace(6), InfoBox("One"), InfoBox("Two", InfoBoxType.Error)]
        [Button]
        public void Run()
        {
        }
    }
}
