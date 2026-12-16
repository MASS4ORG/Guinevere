using Autoformers;
using Guinevere.Tests.Mocks;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>
/// Checks that a parameterized <c>[Button]</c> edits its typed arguments, runs once per click, and honours
/// the read-only and failure policies of its form.
/// </summary>
public sealed class ParameterButtonPolicyTests
{
    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Actions
    {
        public bool Locked { get; set; }
        public List<int> Applied { get; } = [];
        public int Attempts { get; set; }

        [Button("Apply")] public void Apply(int amount) => Applied.Add(amount);

        [Button("Fail")]
        public void Fail(int amount)
        {
            Attempts++;
            throw new InvalidOperationException($"Rejected {amount}");
        }
    }

    static Button ButtonNamed(FormModel form, string identity) =>
        Assert.Single(form.Sections[0].Buttons, button => button.Identity == identity);

    static LayoutNode? FindAction(Gui gui, string identity) =>
        Walk(gui.RootNode!).FirstOrDefault(node => node.Id.EndsWith($"/b{identity}", StringComparison.Ordinal));

    static IEnumerable<LayoutNode> Walk(LayoutNode node) =>
        node.Children.SelectMany(Walk).Prepend(node);

    /// <summary>A typed argument set before a click reaches the action once; idle frames never run it.</summary>
    [Fact]
    public void ClickRunsTypedActionOnceAndIdleFramesDoNot()
    {
        using var harness = new FrameHarness(600, 600);
        var target = new Actions();
        var notified = new List<object>();
        var form = FormBuilder.Build(target, new FormOptions { MutationNotifier = notified.Add });
        Assert.True(ButtonNamed(form, "Apply").Arguments[0].SetValue(42));
        void Draw(Gui gui) => gui.Form(form, "form");

        harness.Frame(Draw);
        harness.Frame(Draw);
        Assert.Empty(target.Applied);

        harness.Click(Draw, FrameHarness.Center(FindAction(harness.Gui, "Apply")!));
        harness.Frame(Draw);
        harness.Frame(Draw);

        Assert.Equal([42], target.Applied);
        Assert.Equal([target], notified);
    }

    /// <summary>A form-level read-only policy removes the action, so a click cannot reach it.</summary>
    [Fact]
    public void ReadOnlyFormOffersNoTypedActionAndClicksNothing()
    {
        using var harness = new FrameHarness(600, 600);
        var target = new Actions();
        var form = FormBuilder.Build(target, new FormOptions { ReadOnly = true });
        void Draw(Gui gui) => gui.Form(form, "form");

        Assert.Empty(form.Sections[0].Buttons);
        harness.Frame(Draw);
        Assert.Null(FindAction(harness.Gui, "Apply"));
        Assert.Empty(target.Applied);
    }

    /// <summary>A live read-only rule refuses argument edits and invocation without rebuilding the form.</summary>
    [Fact]
    public void LiveReadOnlyRuleBlocksTypedEditsAndInvocationWithoutRebuild()
    {
        using var harness = new FrameHarness(600, 600);
        var target = new Actions();
        var notified = new List<object>();
        var form = FormBuilder.Build(target, new FormOptions
        {
            ReadOnlyCondition = () => target.Locked,
            MutationNotifier = notified.Add,
        });
        var apply = ButtonNamed(form, "Apply");
        void Draw(Gui gui) => gui.Form(form, "form");
        Assert.True(apply.Arguments[0].SetValue(5));

        target.Locked = true;
        Assert.False(apply.Arguments[0].SetValue(9));
        apply.Invoke();
        harness.Frame(Draw);
        harness.Click(Draw, FrameHarness.Center(FindAction(harness.Gui, "Apply")!));

        Assert.Empty(target.Applied);
        Assert.Empty(notified);
        Assert.Equal(5, apply.Arguments[0].GetValue());

        target.Locked = false;
        harness.Click(Draw, FrameHarness.Center(FindAction(harness.Gui, "Apply")!));

        Assert.Equal([5], target.Applied);
        Assert.Equal([target], notified);
    }

    /// <summary>A live read-only rule greys the action out on each frame and restores it when the rule clears.</summary>
    [Fact]
    public void LiveReadOnlyRuleDisablesActionVisuallyAndRestoresIt()
    {
        using var harness = new FrameHarness(600, 600);
        var target = new Actions();
        var form = FormBuilder.Build(target, new FormOptions { ReadOnlyCondition = () => target.Locked });
        var apply = ButtonNamed(form, "Apply");
        void Draw(Gui gui) => gui.Form(form, "form");
        Assert.True(apply.Arguments[0].SetValue(4));
        harness.Frame(Draw);
        Assert.True(apply.IsEnabled);

        target.Locked = true;
        harness.Frame(Draw);
        Assert.False(apply.IsEnabled);
        harness.Click(Draw, FrameHarness.Center(FindAction(harness.Gui, "Apply")!));
        Assert.Empty(target.Applied);

        target.Locked = false;
        harness.Frame(Draw);
        Assert.True(apply.IsEnabled);
        harness.Click(Draw, FrameHarness.Center(FindAction(harness.Gui, "Apply")!));
        Assert.Equal([4], target.Applied);
    }

    /// <summary>A read-only rule that throws greys the action out and reports the failure.</summary>
    [Fact]
    public void ThrowingReadOnlyRuleDisablesActionVisually()
    {
        var failures = new List<FormFailure>();
        var form = FormBuilder.Build(new Actions(), new FormOptions
        {
            ReadOnlyCondition = static () => throw new InvalidOperationException("Rule failed"),
            FailureReporter = failures.Add,
        });

        Assert.False(ButtonNamed(form, "Apply").IsEnabled);
        Assert.NotEmpty(failures);
        Assert.All(failures, static failure => Assert.Equal(FormFailureKind.Condition, failure.Kind));
    }

    /// <summary>A throwing action runs once, reports its unwrapped exception, and skips the mutation notice.</summary>
    [Fact]
    public void ThrowingActionRunsOnceReportsUnwrappedFailureAndSkipsNotification()
    {
        var failures = new List<FormFailure>();
        var notified = new List<object>();
        var target = new Actions();
        var form = FormBuilder.Build(target, new FormOptions
        {
            FailureReporter = failures.Add,
            MutationNotifier = notified.Add,
        });
        var fail = ButtonNamed(form, "Fail");
        Assert.True(Assert.Single(fail.Arguments).SetValue(3));

        fail.Invoke();

        Assert.Equal(1, target.Attempts);
        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Action, failure.Kind);
        Assert.Equal("Fail", failure.Member);
        var exception = Assert.IsType<InvalidOperationException>(failure.Exception);
        Assert.Equal("Rejected 3", exception.Message);
        Assert.Empty(notified);
    }

    /// <summary>A click on a throwing action still runs it exactly once and leaves the form drawable.</summary>
    [Fact]
    public void ClickOnThrowingActionRunsOnceAndFormKeepsDrawing()
    {
        using var harness = new FrameHarness(600, 600);
        var target = new Actions();
        var failures = new List<FormFailure>();
        var form = FormBuilder.Build(target, new FormOptions { FailureReporter = failures.Add });
        void Draw(Gui gui) => gui.Form(form, "form");

        harness.Frame(Draw);
        harness.Click(Draw, FrameHarness.Center(FindAction(harness.Gui, "Fail")!));
        harness.Frame(Draw);

        Assert.Equal(1, target.Attempts);
        Assert.Single(failures);
        Assert.NotNull(FindAction(harness.Gui, "Fail"));
    }

    /// <summary>A refused argument keeps the previous typed value, which is the one the action receives.</summary>
    [Fact]
    public void RefusedArgumentWriteKeepsThePreviousValueForTheAction()
    {
        var target = new Actions();
        var apply = ButtonNamed(FormBuilder.Build(target), "Apply");
        var argument = Assert.Single(apply.Arguments);

        Assert.True(argument.SetValue(7));
        Assert.False(argument.SetValue(null));
        Assert.Equal(7, argument.GetValue());
        apply.Invoke();

        Assert.Equal([7], target.Applied);
    }

    /// <summary>A read-only rule that throws fails closed: edits are refused and the action never runs.</summary>
    [Fact]
    public void ThrowingReadOnlyRuleFailsClosedAndNeverInvokes()
    {
        var failures = new List<FormFailure>();
        var target = new Actions();
        var form = FormBuilder.Build(target, new FormOptions
        {
            ReadOnlyCondition = static () => throw new InvalidOperationException("Rule failed"),
            FailureReporter = failures.Add,
        });
        var apply = ButtonNamed(form, "Apply");

        Assert.False(Assert.Single(apply.Arguments).SetValue(1));
        apply.Invoke();

        Assert.Empty(target.Applied);
        Assert.NotEmpty(failures);
        Assert.All(failures, static failure => Assert.Equal(FormFailureKind.Condition, failure.Kind));
    }
}
