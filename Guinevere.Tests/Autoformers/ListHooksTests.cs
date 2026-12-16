using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>
/// Verifies the rendering side of <c>[ListDrawerSettings]</c>: the initial fold state, row tints, the drawing hooks
/// and element labels read from methods.
/// </summary>
public sealed class ListHooksTests
{
    sealed class Hooked
    {
        public List<string> Log { get; } = [];

        public bool Throw { get; set; }

        [ListDrawerSettings(OnBeginListElementGUI = nameof(Begin), OnEndListElementGUI = nameof(End),
            OnTitleBarGUI = nameof(Title), ElementColor = nameof(Tint))]
        public List<int> Values { get; set; } = [1, 2];

        public List<int> Collapsed { get; set; } = [1];

        void Begin(int index) => Log.Add($"begin {index}");

        void End(Gui gui, int index)
        {
            Log.Add($"end {index} {gui.Pass}");
            if (Throw)
            {
                throw new InvalidOperationException("end failed");
            }
        }

        void Title() => Log.Add("title");

        System.Drawing.Color Tint(int index, Color defaultColor)
        {
            Log.Add($"tint {index}");
            return System.Drawing.Color.FromArgb(255, 200, 0, 0);
        }
    }

    sealed class Collapsing
    {
        [ListDrawerSettings(DefaultExpandedState = false)]
        public List<int> Closed { get; set; } = [1, 2];

        public List<int> Open { get; set; } = [1, 2];
    }

    sealed class Broken
    {
        [ListDrawerSettings(OnTitleBarGUI = "Missing", ElementColor = nameof(Wrong))]
        public List<int> Values { get; set; } = [1];

        void Wrong(string text) { }
    }

    sealed class Named
    {
        public string Caption() => "from method";

        public override string ToString() => "from ToString";
    }

    sealed class Tinted
    {
        public int Calls { get; private set; }

        [ListDrawerSettings(ElementColor = nameof(Pick))]
        public List<int> Values { get; set; } = [1];

        Color Pick(int index)
        {
            Calls++;
            return Color.FromArgb(255, 1, 2, 3);
        }
    }

    static FormField Field(object target, string name, List<FormFailure>? failures = null) =>
        FormField.ForMember(target.GetType().GetProperty(name)!, target,
            new FormOptions { FailureReporter = failure => failures?.Add(failure) });

    static LayoutNode? Find(Gui gui, string id) => Walk(gui.RootNode!).FirstOrDefault(node => node.Id == id);

    static IEnumerable<LayoutNode> Walk(LayoutNode node) => node.Children.SelectMany(Walk).Prepend(node);

    static Gui Render(FormRenderContext context, params FormField[] fields)
    {
        var harness = new FrameHarness(800, 1200);
        void Draw(Gui gui)
        {
            using (gui.Node(-1, -1, "root").ExpandWidth().Direction(Axis.Vertical).Enter())
            {
                for (var i = 0; i < fields.Length; i++)
                {
                    gui.FormField(fields[i], $"f{i}", context);
                }
            }
        }

        harness.Frame(Draw);
        harness.Frame(Draw);
        return harness.Gui;
    }

    [Fact]
    public void ListStartsCollapsedWhenDefaultExpandedStateIsFalse()
    {
        var target = new Collapsing();

        var gui = Render(new FormRenderContext(), Field(target, nameof(Collapsing.Closed)),
            Field(target, nameof(Collapsing.Open)));

        Assert.Null(Find(gui, "f0/entry0"));
        Assert.NotNull(Find(gui, "f1/entry0"));
    }

    [Fact]
    public void TheUsersFoldingSurvivesLaterFrames()
    {
        using var harness = new FrameHarness(800, 1200);
        var context = new FormRenderContext();
        var field = Field(new Collapsing(), nameof(Collapsing.Closed));
        void Draw(Gui gui) => gui.FormField(field, "closed", context);

        harness.Frame(Draw);
        context.Collapsed.Remove("closed");
        harness.Frame(Draw);

        Assert.NotNull(Find(harness.Gui, "closed/entry0"));
    }

    [Fact]
    public void HooksRunInBothPassesAndTheTintIsReadOncePerFrame()
    {
        using var harness = new FrameHarness(800, 1200);
        var target = new Hooked();
        var field = Field(target, nameof(Hooked.Values));
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.FormField(field, "values", context);

        harness.Frame(Draw);
        target.Log.Clear();
        harness.Frame(Draw);

        Assert.Equal(2, target.Log.Count(static entry => entry == "title"));
        Assert.Equal(2, target.Log.Count(static entry => entry == "begin 0"));
        Assert.Contains("end 1 Pass1Build", target.Log);
        Assert.Contains("end 1 Pass2Render", target.Log);
        Assert.Single(target.Log, static entry => entry == "tint 0");
        Assert.Single(target.Log, static entry => entry == "tint 1");
        Assert.NotNull(Find(harness.Gui, "values/entry0/block"));
    }

    [Fact]
    public void AThrowingHookIsReportedOncePerFrameAndDrawingContinues()
    {
        using var harness = new FrameHarness(800, 1200);
        var target = new Hooked { Throw = true };
        var failures = new List<FormFailure>();
        var field = Field(target, nameof(Hooked.Values), failures);
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.FormField(field, "values", context);

        harness.Frame(Draw);
        failures.Clear();
        harness.Frame(Draw);

        Assert.Equal(2, failures.Count(static failure => failure.Kind == FormFailureKind.Callback));
        Assert.NotNull(Find(harness.Gui, "values/entry1"));
    }

    [Fact]
    public void UnboundHookNamesAreReportedAndSkipped()
    {
        using var harness = new FrameHarness(800, 1200);
        var failures = new List<FormFailure>();
        var field = Field(new Broken(), nameof(Broken.Values), failures);
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.FormField(field, "values", context);

        harness.Frame(Draw);

        Assert.Equal(2, failures.Count(static failure => failure.Kind == FormFailureKind.Presentation));
        Assert.NotNull(Find(harness.Gui, "values/entry0"));
    }

    [Fact]
    public void ARowTintMethodWithoutTheDefaultColorBinds()
    {
        using var harness = new FrameHarness(800, 1200);
        var target = new Tinted();
        var field = Field(target, nameof(Tinted.Values));
        var context = new FormRenderContext();

        harness.Frame(gui => gui.FormField(field, "values", context));

        Assert.Equal(1, target.Calls);
    }

    [Fact]
    public void ElementLabelsReadMethodsAndAcceptTheDollarPrefix()
    {
        var element = new Named();

        Assert.Equal("from method", FormGroups.ElementLabel(element, nameof(Named.Caption)));
        Assert.Equal("from method", FormGroups.ElementLabel(element, "$Caption"));
        Assert.Equal("from ToString", FormGroups.ElementLabel(element, nameof(ToString)));
    }
}
