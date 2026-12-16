using Autoformers;
using Guinevere.Tests.Mocks;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>
/// Checks that <c>[ShowIf]</c>, <c>[HideIf]</c>, <c>[EnableIf]</c> and <c>[DisableIf]</c> on a <c>[Button]</c>
/// method follow the field rules: live, per owner, failing closed with a report, and never running while disabled.
/// </summary>
public sealed class ButtonConditionsTests
{
    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Panel
    {
        public bool Ready { get; set; }
        public int Mode { get; set; }
        public List<string> Runs { get; } = [];

        [Button("Shown")] [ShowIf(nameof(Ready))] public void ShownWhenReady() => Runs.Add("shown");
        [Button("Hidden")] [HideIf(nameof(Ready))] public void HiddenWhenReady() => Runs.Add("hidden");
        [Button("Enabled")] [EnableIf(nameof(Ready))] public void EnabledWhenReady() => Runs.Add("enabled");
        [Button("Disabled")] [DisableIf(nameof(Ready))] public void DisabledWhenReady() => Runs.Add("disabled");
        [Button("Mode")] [ShowIf(nameof(Mode), 2)] public void AtModeTwo() => Runs.Add("mode");
        [Button("Both")] [ShowIf(nameof(Ready))] [ShowIf(nameof(Mode), 2)]
        public void ReadyAtModeTwo() => Runs.Add("both");
        [Button("Mistyped")] [ShowIf(nameof(Mode), "two")] public void MistypedValue() => Runs.Add("mistyped");
        [Button("Missing")] [ShowIf("Nowhere")] public void MissingMember() => Runs.Add("missing");
        [Button("Throws")] [ShowIf(nameof(Explodes))] [EnableIf(nameof(Explodes))]
        public void ThrowingRules() => Runs.Add("throws");

        public bool Explodes() => throw new InvalidOperationException("Rule failed");
    }

    /// <summary>A rule that alternates on each read, so only a per-frame snapshot keeps the two passes equal.</summary>
    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Flicker
    {
        int _reads;

        bool Alternates() => _reads++ % 2 == 0;

        [Button("Flicker")] [ShowIf(nameof(Alternates))] public void Tick() { }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Grouped
    {
        public bool Ready { get; set; }

        [Button("Gated")] [ButtonGroup("Gate")] [ShowIf(nameof(Ready))] public void Gated() { }
        [Button("Partly")] [ButtonGroup("Gate")] [HideIf(nameof(Ready))] public void Partly() { }
        [Button("Row")] [HorizontalGroup("Row")] [ShowIf(nameof(Ready))] public void InRow() { }
        [Button("Always")] public void Always() { }
    }

    static Button ButtonNamed(IEnumerable<Button> buttons, string identity) =>
        Assert.Single(buttons, button => button.Identity == identity);

    static LayoutNode? FindAction(Gui gui, string identity) =>
        Walk(gui.RootNode!).FirstOrDefault(node => node.Id.EndsWith($"/b{identity}", StringComparison.Ordinal));

    /// <summary>Whether a horizontal or other attribute group is drawn; button groups have no such node.</summary>
    static bool HasGroupNode(Gui gui) =>
        Walk(gui.RootNode!).Any(static node => node.Id.EndsWith("/group", StringComparison.Ordinal));

    static IEnumerable<LayoutNode> Walk(LayoutNode node) =>
        node.Children.SelectMany(Walk).Prepend(node);

    /// <summary>A show rule hides the action until it holds and a hide rule does the opposite, both read live.</summary>
    [Fact]
    public void ShowAndHideRulesFollowTheirMemberLive()
    {
        var panel = new Panel();
        var buttons = FormBuilder.Build(panel).Sections[0].Buttons;

        Assert.False(ButtonNamed(buttons, "ShownWhenReady").IsVisible);
        Assert.True(ButtonNamed(buttons, "HiddenWhenReady").IsVisible);

        panel.Ready = true;

        Assert.True(ButtonNamed(buttons, "ShownWhenReady").IsVisible);
        Assert.False(ButtonNamed(buttons, "HiddenWhenReady").IsVisible);
    }

    /// <summary>An enable or disable rule greys an action out but never hides it.</summary>
    [Fact]
    public void EnableAndDisableRulesGreyOutWithoutHiding()
    {
        var panel = new Panel();
        var buttons = FormBuilder.Build(panel).Sections[0].Buttons;

        Assert.False(ButtonNamed(buttons, "EnabledWhenReady").IsEnabled);
        Assert.True(ButtonNamed(buttons, "DisabledWhenReady").IsEnabled);

        panel.Ready = true;

        Assert.True(ButtonNamed(buttons, "EnabledWhenReady").IsEnabled);
        Assert.False(ButtonNamed(buttons, "DisabledWhenReady").IsEnabled);
        Assert.True(ButtonNamed(buttons, "DisabledWhenReady").IsVisible);
    }

    /// <summary>An explicit value compares the member for equality, and several show rules must all hold.</summary>
    [Fact]
    public void ExpectedValueAndStackedShowRulesCompareTheirMembers()
    {
        var panel = new Panel { Mode = 1 };
        var buttons = FormBuilder.Build(panel).Sections[0].Buttons;

        Assert.False(ButtonNamed(buttons, "AtModeTwo").IsVisible);
        Assert.False(ButtonNamed(buttons, "ReadyAtModeTwo").IsVisible);

        panel.Mode = 2;
        Assert.True(ButtonNamed(buttons, "AtModeTwo").IsVisible);
        Assert.False(ButtonNamed(buttons, "ReadyAtModeTwo").IsVisible);

        panel.Ready = true;
        Assert.True(ButtonNamed(buttons, "ReadyAtModeTwo").IsVisible);
    }

    /// <summary>A rule that cannot bind hides or disables its action and reports why.</summary>
    [Fact]
    public void UnbindableRulesFailClosedAndReport()
    {
        var failures = new List<FormFailure>();
        var buttons = FormBuilder.Build(new Panel(), new FormOptions { FailureReporter = failures.Add })
            .Sections[0].Buttons;

        Assert.False(ButtonNamed(buttons, "MissingMember").IsVisible);
        Assert.False(ButtonNamed(buttons, "MistypedValue").IsVisible);
        Assert.Equal(["MissingMember", "MistypedValue"],
            failures.Where(static failure => failure.Kind == FormFailureKind.Condition)
                .Select(static failure => failure.Member).Order());
    }

    /// <summary>A throwing show rule hides its action and a throwing enable rule disables it; both are reported.</summary>
    [Fact]
    public void ThrowingRulesFailClosedAndReportTheFailure()
    {
        var failures = new List<FormFailure>();
        var buttons = FormBuilder.Build(new Panel(), new FormOptions { FailureReporter = failures.Add })
            .Sections[0].Buttons;

        Assert.False(ButtonNamed(buttons, "ThrowingRules").IsVisible);
        Assert.False(ButtonNamed(buttons, "ThrowingRules").IsEnabled);
        Assert.Equal(2, failures.Count(static failure => failure.Kind == FormFailureKind.Condition
            && failure.Member == "ThrowingRules"));
    }

    /// <summary>Invoking a disabled action directly runs nothing; once its rule holds, the same call runs it.</summary>
    [Fact]
    public void DisabledActionDoesNotRunWhenInvokedDirectly()
    {
        var panel = new Panel();
        var enabled = ButtonNamed(FormBuilder.Build(panel).Sections[0].Buttons, "EnabledWhenReady");

        enabled.Invoke();
        Assert.Empty(panel.Runs);

        panel.Ready = true;
        enabled.Invoke();
        Assert.Equal(["enabled"], panel.Runs);
    }

    /// <summary>Each owner's section evaluates its own rules, so a multi-object form shows each its own state.</summary>
    [Fact]
    public void RulesEvaluateAgainstEachSectionsOwner()
    {
        var first = ButtonNamed(FormBuilder.Section(new Panel { Ready = true }, "First").Buttons, "EnabledWhenReady");
        var second = ButtonNamed(FormBuilder.Section(new Panel(), "Second").Buttons, "EnabledWhenReady");

        Assert.True(first.IsEnabled);
        Assert.False(second.IsEnabled);
    }

    /// <summary>A hidden action draws no control until its rule holds; a click on a shown action runs it.</summary>
    [Fact]
    public void HiddenActionIsNotDrawnUntilItsRuleHolds()
    {
        using var harness = new FrameHarness(600, 600);
        var panel = new Panel();
        var form = FormBuilder.Build(panel);
        void Draw(Gui gui) => gui.Form(form, "form");

        harness.Frame(Draw);
        Assert.Null(FindAction(harness.Gui, "ShownWhenReady"));
        Assert.NotNull(FindAction(harness.Gui, "HiddenWhenReady"));

        panel.Ready = true;
        harness.Frame(Draw);
        Assert.NotNull(FindAction(harness.Gui, "ShownWhenReady"));
        Assert.Null(FindAction(harness.Gui, "HiddenWhenReady"));

        harness.Click(Draw, FrameHarness.Center(FindAction(harness.Gui, "ShownWhenReady")!));
        Assert.Equal(["shown"], panel.Runs);
    }

    /// <summary>A disabled action is drawn greyed and a click on it runs nothing, until its rule clears.</summary>
    [Fact]
    public void DisabledActionIsDrawnButClickDoesNotRun()
    {
        using var harness = new FrameHarness(600, 600);
        var panel = new Panel();
        var form = FormBuilder.Build(panel);
        void Draw(Gui gui) => gui.Form(form, "form");

        harness.Frame(Draw);
        Assert.NotNull(FindAction(harness.Gui, "EnabledWhenReady"));
        harness.Click(Draw, FrameHarness.Center(FindAction(harness.Gui, "EnabledWhenReady")!));
        Assert.Empty(panel.Runs);

        panel.Ready = true;
        harness.Frame(Draw);
        harness.Click(Draw, FrameHarness.Center(FindAction(harness.Gui, "EnabledWhenReady")!));
        Assert.Equal(["enabled"], panel.Runs);
    }

    /// <summary>A group keeps drawing while one of its actions is shown, and drops away when none is.</summary>
    [Fact]
    public void GroupsDrawOnlyWhileTheyHoldAVisibleAction()
    {
        using var harness = new FrameHarness(600, 600);
        var panel = new Grouped();
        var form = FormBuilder.Build(panel);
        void Draw(Gui gui) => gui.Form(form, "form");

        harness.Frame(Draw);
        Assert.Null(FindAction(harness.Gui, "Gated"));
        Assert.NotNull(FindAction(harness.Gui, "Partly"));
        Assert.Null(FindAction(harness.Gui, "InRow"));
        Assert.NotNull(FindAction(harness.Gui, "Always"));
        Assert.False(HasGroupNode(harness.Gui));

        panel.Ready = true;
        harness.Frame(Draw);
        Assert.NotNull(FindAction(harness.Gui, "Gated"));
        Assert.Null(FindAction(harness.Gui, "Partly"));
        Assert.NotNull(FindAction(harness.Gui, "InRow"));
        Assert.True(HasGroupNode(harness.Gui));
    }

    /// <summary>A rule is read once per frame in the build pass, so the render pass draws what that pass decided.</summary>
    [Fact]
    public void VisibilityIsReadOncePerFrame()
    {
        using var harness = new FrameHarness(600, 600);
        var form = FormBuilder.Build(new Flicker());
        void Draw(Gui gui) => gui.Form(form, "form");

        harness.Frame(Draw);
        Assert.NotNull(FindAction(harness.Gui, "Tick"));

        harness.Frame(Draw);
        Assert.Null(FindAction(harness.Gui, "Tick"));
    }
}
