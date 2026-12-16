using Autoformers;
using Guinevere.Tests.Mocks;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>
/// Odin parity of <c>[Button]</c> (sizes, styles, results, statics, ordering), <c>[InlineButton]</c>,
/// <c>[InlineEditor]</c> and static <c>[Show]</c> members.
/// </summary>
public sealed class ButtonParityTests
{
    sealed class Child
    {
        public int A { get; set; }
        public int B { get; set; }
    }

    [InlineEditor(ObjectFieldMode = InlineEditorObjectFieldModes.Hidden, DrawHeader = true)]
    sealed class Typed
    {
        public int X { get; set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Tools
    {
        public static int StaticCalls;
        public int Count { get; set; }
        public string Title { get; set; } = "Dynamic";
        public int Seen { get; set; }

        [SetOrder(-1)] public int Early { get; set; }
        public int Plain { get; set; }
        [SetOrder(10)] public int Late { get; set; }

        [Button("$Title")] public void Dynamic() { }
        [Button("$Nothing")] public void Broken() { }
        [Button] public int Add(int amount) => Count += amount;
        [Button(DrawResult = false)] public int Quiet() => 1;
        [Button(ButtonStyle.Box, Expanded = false)] public void Boxed(int value) => Seen = value;
        [Button(ButtonStyle.FoldoutButton, Expanded = false)] public void Folded(int value) => Seen = value;
        [Button(ButtonStyle.CompactBox)] public void Compact(int value) => Seen = value;
        [Button(DisplayParameters = false)] public void Silent(int value = 7) => Seen = value;
        [Button] public static void Global() => StaticCalls++;
        [Button, SetOrder(5)] public void Ordered() { }
        [Button] public void Unordered() { }
    }

    sealed class StaticShow
    {
        [Show] public static int Shared { get; set; }
        public static int Ignored { get; set; }
    }

    sealed class Inlines
    {
        public bool CanAdd { get; set; }
        public int Seen { get; set; }

        [InlineButton(nameof(Record), "Add", ShowIf = nameof(CanAdd), ButtonColor = "#ff0000",
            IconAlignment = IconAlignment.RightEdge)]
        [InlineButton(nameof(Lost), ShowIf = "Missing")]
        public int Count { get; set; }

        [InlineButton(nameof(Double))] public int Number { get; set; }
        [InlineButton(nameof(Make))] public string Name { get; set; } = "";

        void Record(int value) => Seen = value;
        int Double(int value) => value * 2;
        string Make() => "made";
        void Lost() { }
    }

    sealed class EditorHost
    {
        [InlineEditor] public Child Boxed { get; set; } = new();
        [InlineEditor(ObjectFieldMode = InlineEditorObjectFieldModes.Foldout, Expanded = false)]
        public Child Folded { get; set; } = new();
        [InlineEditor(ObjectFieldMode = InlineEditorObjectFieldModes.Hidden, DrawHeader = true)]
        public Child Hidden { get; set; } = new();
        [InlineEditor(ObjectFieldMode = InlineEditorObjectFieldModes.CompletelyHidden, DrawHeader = true)]
        public Child Bare { get; set; } = new();
        [InlineEditor(ObjectFieldMode = InlineEditorObjectFieldModes.Foldout, MaxHeight = 20)]
        public Child Scrolled { get; set; } = new();
        public Typed Auto { get; set; } = new();
    }

    static Button Named(FormModel form, string identity) =>
        Assert.Single(form.Sections[0].Buttons, button => button.Identity == identity);

    static LayoutNode? Find(Gui gui, string suffix) => Walk(gui.RootNode!)
        .FirstOrDefault(node => node.Id.EndsWith(suffix, StringComparison.Ordinal));

    static IEnumerable<LayoutNode> Walk(LayoutNode node) => node.Children.SelectMany(Walk).Prepend(node);

    static IEnumerable<string> Order(FormModel form) => form.Sections[0].Layout
        .Select(static item => item.Field?.Name ?? item.Button!.Identity!);

    [Fact]
    public void AttributeOverloadsAndDefinedFlagsFollowOdin()
    {
        Assert.Equal(31, new ButtonAttribute(31).ButtonHeight);
        Assert.Equal(ButtonSize.Gigantic, new ButtonAttribute(ButtonSize.Gigantic).Size);
        var styled = new ButtonAttribute("Go", 22, ButtonStyle.Box);
        Assert.Equal(("Go", 22, ButtonStyle.Box), (styled.Label, styled.ButtonHeight, styled.Style));
        var plain = new ButtonAttribute();
        Assert.False(plain.HasDefinedStretch || plain.HasDefinedButtonAlignment || plain.HasDefinedIcon
            || plain.HasDefinedButtonHeight || plain.HasDefinedButtonIconAlignment);
        Assert.True(plain.Stretch && plain.DisplayParameters && plain.DrawResult && plain.DirtyOnClick);
        plain.Stretch = false;
        Assert.True(plain.HasDefinedStretch);
    }

    [Fact]
    public void ButtonKeepsItsLastResultAndHonoursDrawResult()
    {
        var target = new Tools();
        var form = FormBuilder.Build(target);
        var add = Named(form, nameof(Tools.Add));
        Assert.False(add.HasResult);

        Assert.True(add.Arguments[0].SetValue(3));
        add.Invoke();

        Assert.True(add.HasResult);
        Assert.Equal(3, add.LastResult);
        Assert.Equal(typeof(int), add.ResultType);
        Assert.Null(Named(form, nameof(Tools.Quiet)).ResultType);
        Assert.True(Named(FormBuilder.Build(target), nameof(Tools.Add)).HasResult);
    }

    [Fact]
    public void StaticMethodsBecomeButtons()
    {
        var before = Tools.StaticCalls;
        Named(FormBuilder.Build(new Tools()), nameof(Tools.Global)).Invoke();
        Assert.Equal(before + 1, Tools.StaticCalls);
    }

    [Fact]
    public void SetOrderSortsButtonsWithFieldsAndTiesKeepFieldsFirst()
    {
        var order = Order(FormBuilder.Build(new Tools())).ToArray();
        Assert.True(Array.IndexOf(order, nameof(Tools.Early)) < Array.IndexOf(order, nameof(Tools.Plain)));
        Assert.True(Array.IndexOf(order, nameof(Tools.Plain)) < Array.IndexOf(order, nameof(Tools.Unordered)));
        Assert.True(Array.IndexOf(order, nameof(Tools.Unordered)) < Array.IndexOf(order, nameof(Tools.Ordered)));
        Assert.True(Array.IndexOf(order, nameof(Tools.Ordered)) < Array.IndexOf(order, nameof(Tools.Late)));
    }

    [Fact]
    public void DynamicLabelIsResolvedAndABadMemberIsReported()
    {
        using var harness = new FrameHarness(600, 800);
        var failures = new List<FormFailure>();
        var form = FormBuilder.Build(new Tools(), new FormOptions { FailureReporter = failures.Add });
        void Draw(Gui gui) => gui.Form(form, "form");

        harness.Frame(Draw);
        harness.Frame(Draw);

        Assert.Contains(failures, failure => failure.Kind == FormFailureKind.Presentation
            && failure.Member == "Broken");
        Assert.DoesNotContain(failures, failure => failure.Member == "Dynamic");
    }

    [Fact]
    public void ParameterStylesFrameTheEditorsAndFoldStateStartsFromExpanded()
    {
        using var harness = new FrameHarness(600, 800);
        var form = FormBuilder.Build(new Tools());
        void Draw(Gui gui) => gui.Form(form, "form");

        harness.Frame(Draw);
        harness.Frame(Draw);

        Assert.NotNull(Find(harness.Gui, "/bCompact/box"));
        Assert.NotNull(Find(harness.Gui, "/bCompact/a0"));
        Assert.NotNull(Find(harness.Gui, "/bBoxed/box"));
        Assert.Null(Find(harness.Gui, "/bBoxed/a0"));
        Assert.NotNull(Find(harness.Gui, "/bFolded/fold/toggle"));
        Assert.Null(Find(harness.Gui, "/bFolded/a0"));
        Assert.Null(Find(harness.Gui, "/bSilent/a0"));
        Assert.NotNull(Find(harness.Gui, "/bAdd/a0"));

        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "/bFolded/fold/toggle")!));
        harness.Frame(Draw);
        Assert.NotNull(Find(harness.Gui, "/bFolded/a0"));
    }

    [Fact]
    public void HiddenParametersInvokeWithTheirDefaults()
    {
        using var harness = new FrameHarness(600, 800);
        var target = new Tools();
        var form = FormBuilder.Build(target);
        void Draw(Gui gui) => gui.Form(form, "form");

        harness.Frame(Draw);
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "/bSilent")!));

        Assert.Equal(7, target.Seen);
    }

    [Fact]
    public void ClickShowsTheResultBelowTheButton()
    {
        using var harness = new FrameHarness(600, 800);
        var form = FormBuilder.Build(new Tools());
        void Draw(Gui gui) => gui.Form(form, "form");

        harness.Frame(Draw);
        Assert.Null(Find(harness.Gui, "/bAdd/result"));
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "/bAdd")!));
        harness.Frame(Draw);
        harness.Frame(Draw);

        Assert.NotNull(Find(harness.Gui, "/bAdd/result"));
    }

    [Fact]
    public void StaticShowMembersAreIncludedAndWrittenOnce()
    {
        var members = FormBuilder.EditableMembers(typeof(StaticShow)).Select(static member => member.Name);
        Assert.Equal([nameof(StaticShow.Shared)], members);

        var notified = new List<object>();
        var options = new FormOptions { MutationNotifier = notified.Add };
        var first = FormBuilder.Section(new StaticShow(), "a", options).Fields.Single();
        var second = FormBuilder.Section(new StaticShow(), "b", options).Fields.Single();
        var combined = FormField.Combine([first, second]);

        Assert.Single(combined.Sources);
        Assert.True(combined.SetValue(5));
        Assert.Equal(5, StaticShow.Shared);
        Assert.Single(notified);
    }

    [Fact]
    public void InlineButtonRunsValueMethodsAndAssignsReturnedValues()
    {
        var target = new Inlines { Number = 4 };
        var notified = new List<object>();
        var options = new FormOptions { MutationNotifier = notified.Add };
        FormField Field(string name) => FormField.ForMember(typeof(Inlines).GetProperty(name)!, target, options);

        Field(nameof(Inlines.Count)).InlineButtons[0].Invoke();
        Assert.Equal(0, target.Seen);

        notified.Clear();
        var number = Field(nameof(Inlines.Number));
        number.InlineButtons[0].Invoke();
        Assert.Equal(8, target.Number);
        Assert.Single(notified);

        Field(nameof(Inlines.Name)).InlineButtons[0].Invoke();
        Assert.Equal("made", target.Name);
    }

    [Fact]
    public void InlineButtonShowIfAndColorsBindToTheButton()
    {
        var failures = new List<FormFailure>();
        var target = new Inlines();
        var field = FormField.ForMember(typeof(Inlines).GetProperty(nameof(Inlines.Count))!, target,
            new FormOptions { FailureReporter = failures.Add });

        var add = field.InlineButtons[0];
        Assert.False(add.IsVisible);
        target.CanAdd = true;
        Assert.True(add.IsVisible);
        Assert.Equal("#ff0000", add.ButtonColor);
        Assert.Equal(IconAlignment.RightEdge, add.IconAlignment);

        Assert.False(field.InlineButtons[1].IsVisible);
        Assert.Contains(failures, static failure => failure.Kind == FormFailureKind.Condition);
    }

    [Fact]
    public void InlineEditorModesShapeTheNestedForm()
    {
        using var harness = new FrameHarness(600, 800);
        var host = new EditorHost();
        var fields = typeof(EditorHost).GetProperties()
            .ToDictionary(static property => property.Name, property => FormField.ForMember(property, host));
        void Draw(Gui gui)
        {
            using (gui.Node(-1, -1, "root").ExpandWidth().Direction(Axis.Vertical).Enter())
            {
                foreach (var (name, field) in fields)
                {
                    gui.FormField(field, name.ToLowerInvariant());
                }
            }
        }

        harness.Frame(Draw);
        harness.Frame(Draw);
        var gui = harness.Gui;

        Assert.NotNull(Find(gui, "boxed/box"));
        Assert.Null(Find(gui, "boxed/head/arrow"));
        Assert.NotNull(Find(gui, "boxed/body"));

        Assert.NotNull(Find(gui, "folded/head/arrow"));
        Assert.Null(Find(gui, "folded/body"));

        Assert.Null(Find(gui, "hidden/head"));
        Assert.NotNull(Find(gui, "hidden/type"));
        Assert.NotNull(Find(gui, "hidden/body"));

        Assert.Null(Find(gui, "bare/head"));
        Assert.Null(Find(gui, "bare/type"));
        Assert.NotNull(Find(gui, "bare/body"));

        Assert.Null(Find(gui, "auto/head"));
        Assert.NotNull(Find(gui, "auto/type"));

        Assert.True(Find(gui, "scrolled/body")!.Rect.H <= 20.5f);
    }
}
