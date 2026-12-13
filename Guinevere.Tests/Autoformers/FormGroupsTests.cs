using System.Reflection;
using System.Reflection.Emit;
using Autoformers;
using Guinevere.Tests.Mocks;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class FormGroupsTests
{
    [Fact]
    public void FormModelDescribesNestedGroupOrderingAndMembership()
    {
        var layout = FormBuilder.Build(new NestedLayout()).Sections[0].Layout;
        var outer = Assert.Single(layout).Group!;
        var inner = Assert.Single(outer.Items).Group!;

        Assert.Equal(FormGroupKind.Box, outer.Kind);
        Assert.Equal("Settings", outer.Name);
        Assert.Equal(FormGroupKind.Foldout, inner.Kind);
        Assert.Equal("Advanced", inner.Name);
        Assert.Equal(nameof(NestedLayout.Value), Assert.Single(inner.Items).Field!.Name);
    }

    [Fact]
    public void LayoutDescribesAllAddedGroupKindsInMemberOrder()
    {
        var layout = FormBuilder.Build(new VarietySettings()).Sections[0].Layout;
        var kinds = layout.Where(static item => item.Group is not null)
            .Select(static item => item.Group!.Kind).ToArray();

        Assert.Equal([FormGroupKind.Tab, FormGroupKind.Horizontal, FormGroupKind.Vertical, FormGroupKind.Column,
            FormGroupKind.Title, FormGroupKind.Toggle, FormGroupKind.Button], kinds);
    }

    [Fact]
    public void DisplayFieldsWithoutMetadataRemainAtTheLayoutRoot()
    {
        var target = new object();
        var field = FormField.Display("Computed", target, static () => 1);

        var item = Assert.Single(FormLayout.Build([field]));

        Assert.Same(field, item.Field);
        Assert.Null(item.Group);
    }

    [Fact]
    public void HorizontalGroupLaysOutItsMembersSideBySide()
    {
        using var harness = new FrameHarness(800, 1200);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new HorizontalSettings()), "horizontal",
            new FormRenderContext()));

        var first = Find(harness.Gui, "horizontal/s0/group0/f0")!.Rect;
        var second = Find(harness.Gui, "horizontal/s0/group0/f1")!.Rect;
        Assert.True(second.X >= first.X + first.W);
    }

    [Fact]
    public void NestedGroupRendersAndRetainsFoldStateAcrossFrames()
    {
        using var harness = new FrameHarness(800, 1200);
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(new NestedLayout()), "nested", context);

        harness.Frame(Draw);
        var innerId = "nested/s0/group0/group0";
        Assert.NotNull(Find(harness.Gui, $"{innerId}/head/label"));
        Assert.NotNull(Find(harness.Gui, $"{innerId}/f0"));

        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, $"{innerId}/head/label")!));
        harness.Frame(Draw);
        Assert.Contains(innerId, context.Collapsed);
        Assert.Null(Find(harness.Gui, $"{innerId}/body"));
    }

    [Fact]
    public void NestedObjectsDrawInACompartmentHoldingHeadingAndBody()
    {
        var gui = Render(new FormRenderContext(), Field(new Outer(), nameof(Outer.Middle)));
        var box = Walk(Find(gui, "f0/box")!).ToList();

        Assert.Contains(Find(gui, "f0/head")!, box);
        Assert.Contains(Find(gui, "f0/body")!, box);
    }

    [Fact]
    public void CompartmentBodyIsIndentedAndSitsRightUnderItsHeading()
    {
        var gui = Render(new FormRenderContext(), Field(new Outer(), nameof(Outer.Middle)));
        var head = Find(gui, "f0/head")!.Rect;
        var body = Find(gui, "f0/body")!.Rect;

        Assert.Equal(head.X + FormIndent.Default, body.X, 0.5f);
        Assert.InRange(body.Y - (head.Y + head.H), 0f, 4f);
    }

    [Fact]
    public void FoldedCompartmentKeepsOnlyItsHeading()
    {
        var gui = Render(new FormRenderContext { Collapsed = { "f0" } }, Field(new Outer(), nameof(Outer.Middle)));

        Assert.NotNull(Find(gui, "f0/box"));
        Assert.NotNull(Find(gui, "f0/head"));
        Assert.Null(Find(gui, "f0/body"));
    }

    [Fact]
    public void AttributeGroupsCollectMembersAndKeepTwoPassLayoutsStable()
    {
        using var harness = new FrameHarness(800, 1200);
        var target = new GroupedSettings();
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target), "settings", context);

        harness.Frame(Draw);
        var firstPassShape = Walk(harness.Gui.RootNode!)
            .Select(static node => (node.Id, node.Rect.W, node.Rect.H)).ToArray();
        harness.Frame(Draw);
        var secondPassShape = Walk(harness.Gui.RootNode!)
            .Select(static node => (node.Id, node.Rect.W, node.Rect.H)).ToArray();

        Assert.Equal(firstPassShape, secondPassShape);
        Assert.NotNull(Find(harness.Gui, "settings/s0/group0/head"));
        Assert.NotNull(Find(harness.Gui, "settings/s0/group0/body"));
        Assert.NotNull(Find(harness.Gui, "settings/s0/group0/f0"));
        Assert.NotNull(Find(harness.Gui, "settings/s0/group0/f1"));
        Assert.NotNull(Find(harness.Gui, "settings/s0/group3/group"));
        Assert.NotNull(Find(harness.Gui, "settings/s0/group3/head"));
        Assert.NotNull(Find(harness.Gui, "settings/s0/group3/body"));
    }

    [Fact]
    public void AttributeFoldoutCollapsesAllMembersAsOneGroup()
    {
        using var harness = new FrameHarness(800, 1200);
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(new GroupedSettings()), "settings", context);

        harness.Frame(Draw);
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "settings/s0/group0/head/label")!));

        Assert.Contains("settings/s0/group0", context.Collapsed);
        Assert.NotNull(Find(harness.Gui, "settings/s0/group0/head"));
        Assert.Null(Find(harness.Gui, "settings/s0/group0/body"));
    }

    [Fact]
    public void TabSelectionShowsOnlyTheSelectedPageAndPersistsAcrossFrames()
    {
        using var harness = new FrameHarness(800, 1200);
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(new TabSettings()), "tabs", context);

        harness.Frame(Draw);
        Assert.NotNull(Find(harness.Gui, "tabs/s0/group0/f0"));
        Assert.Null(Find(harness.Gui, "tabs/s0/group1/f0"));
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "tabs/s0/group1/head")!));
        harness.Frame(Draw);
        Assert.Null(Find(harness.Gui, "tabs/s0/group0/f0"));
        Assert.NotNull(Find(harness.Gui, "tabs/s0/group1/f0"));
    }

    [Fact]
    public void ToggleGroupUsesItsBooleanControllerToShowAndHideMembers()
    {
        using var harness = new FrameHarness(800, 1200);
        var target = new VarietySettings();
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target), "toggle", context);

        harness.Frame(Draw);
        Assert.Null(Find(harness.Gui, "toggle/s0/group5/body"));
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "toggle/s0/group5/enabled")!));
        harness.Frame(Draw);
        Assert.True(target.Enabled);
        Assert.NotNull(Find(harness.Gui, "toggle/s0/group5/body"));
    }

    [Fact]
    public void NonBooleanToggleControllerReportsConditionFailureAndHidesGroup()
    {
        using var harness = new FrameHarness(800, 600);
        var failures = new List<FormFailure>();
        var target = new NonBooleanToggleSettings();
        var options = new FormOptions { FailureReporter = failures.Add };
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target, options), "invalid-toggle", context);

        harness.Frame(Draw);

        Assert.Null(Find(harness.Gui, "invalid-toggle/s0/group0/body"));
        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Condition, failure.Kind);
        Assert.Equal(nameof(NonBooleanToggleSettings.Number), failure.Member);
        Assert.Contains("boolean", failure.Exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A missing toggle controller reports a condition failure and keeps the group hidden.</summary>
    [Fact]
    public void MissingToggleControllerReportsConditionFailureAndHidesGroup()
    {
        using var harness = new FrameHarness(800, 600);
        var failures = new List<FormFailure>();
        var target = new MissingToggleSettings();
        var options = new FormOptions { FailureReporter = failures.Add };
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target, options), "missing-toggle", context);

        harness.Frame(Draw);

        Assert.Null(Find(harness.Gui, "missing-toggle/s0/group0/body"));
        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Condition, failure.Kind);
        Assert.Equal("Missing", failure.Member);
        Assert.Contains("boolean", failure.Exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AmbiguousToggleControllerIsRejected()
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("ToggleControllerTests"),
            AssemblyBuilderAccess.Run);
        var module = assembly.DefineDynamicModule("main");
        var type = module.DefineType("AmbiguousController", TypeAttributes.Public);
        type.DefineField("Enabled", typeof(bool), FieldAttributes.Public);
        var property = type.DefineProperty("Enabled", PropertyAttributes.None, typeof(bool), Type.EmptyTypes);
        var getter = type.DefineMethod("get_Enabled", MethodAttributes.Public | MethodAttributes.SpecialName
            | MethodAttributes.HideBySig, typeof(bool), Type.EmptyTypes);
        getter.GetILGenerator().Emit(OpCodes.Ldc_I4_0);
        getter.GetILGenerator().Emit(OpCodes.Ret);
        property.SetGetMethod(getter);

        var finder = typeof(FormGroups).GetMethod("FindToggleController", BindingFlags.NonPublic | BindingFlags.Static)!;
        var exception = Assert.Throws<TargetInvocationException>(() => finder.Invoke(null, [type.CreateType()!, "Enabled"]));

        Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Contains("ambiguous", exception.InnerException.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ToggleControllerCanBeInheritedAndIsWrittenOnClick()
    {
        using var harness = new FrameHarness(800, 600);
        var target = new InheritedToggleSettings();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target), "inherited-toggle", new FormRenderContext());

        harness.Frame(Draw);
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "inherited-toggle/s0/group0/enabled")!));

        Assert.True(target.IsEnabled);
        Assert.NotNull(Find(harness.Gui, "inherited-toggle/s0/group0/body"));
    }

    [Fact]
    public void FoldoutCanStartCollapsedAndUsesItsDynamicOwnerTitle()
    {
        using var harness = new FrameHarness(800, 1200);
        var target = new DynamicGroupSettings();
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target), "dynamic", context);

        harness.Frame(Draw);
        Assert.Contains("dynamic/s0/group1", context.Collapsed);
        Assert.NotNull(Find(harness.Gui, "dynamic/s0/group1/head/label"));
        Assert.Null(Find(harness.Gui, "dynamic/s0/group1/body"));

        target.GroupTitle = "Updated title";
        harness.Frame(Draw);
        Assert.NotNull(Find(harness.Gui, "dynamic/s0/group1/head/label"));
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "dynamic/s0/group1/head/label")!));
        Assert.DoesNotContain("dynamic/s0/group1", context.Collapsed);
        harness.Frame(Draw);
        Assert.NotNull(Find(harness.Gui, "dynamic/s0/group1/body"));
    }

    [Fact]
    public void MissingDynamicGroupTitleReportsReadFailureAndUsesFallback()
    {
        using var harness = new FrameHarness(800, 600);
        var failures = new List<FormFailure>();
        var target = new MissingDynamicTitleSettings();
        var options = new FormOptions { FailureReporter = failures.Add };
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target, options), "missing-title", context);

        harness.Frame(Draw);

        Assert.NotNull(Find(harness.Gui, "missing-title/s0/group0/head/label"));
        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Read, failure.Kind);
        Assert.Equal("Absent", failure.Member);
        Assert.IsType<MissingMemberException>(failure.Exception);
    }

    [Fact]
    public void VectorAxisLabelsAlignWithTheirNumberEditors()
    {
        var target = new VectorSettings();
        var gui = Render(new FormRenderContext(), Field(target, nameof(VectorSettings.Offset)));
        var axis = Assert.Single(Find(gui, "f0/a0/axis")!.Children).Rect;
        var editor = Find(gui, "f0/a0")!.Rect;

        Assert.Equal(editor.Y + editor.H / 2f, axis.Y + axis.H / 2f, 0.5f);
    }

    [Fact]
    public void SuffixLabelAddsAStyledValueSuffix()
    {
        var gui = Render(new FormRenderContext(), Field(new SuffixSettings(), nameof(SuffixSettings.Speed)));
        var suffix = Find(gui, "f0/suffix");

        Assert.NotNull(suffix);
        Assert.Equal("form-suffix", suffix.StyleTarget?.Type);
        Assert.True(suffix.Rect.W > 0f);
    }

    [Fact]
    public void AttributeGroupsAlsoRenderInsideNestedForms()
    {
        var gui = Render(new FormRenderContext(), Field(new NestedGroups(), nameof(NestedGroups.Options)));

        Assert.NotNull(Find(gui, "f0/group0/head"));
        Assert.NotNull(Find(gui, "f0/group0/body"));
        Assert.NotNull(Find(gui, "f0/group0/f0"));
        Assert.NotNull(Find(gui, "f0/group0/f1"));
    }

    [Fact]
    public void AttributeGroupDrawsItsFieldsWhenCalledDirectly()
    {
        using var harness = new FrameHarness(800, 600);
        var field = Field(new GroupOptions(), nameof(GroupOptions.VSync));
        var context = new FormRenderContext();
        void Draw(Gui gui)
        {
            using (gui.Node(-1, -1, "root").ExpandWidth().Direction(Axis.Vertical).Enter())
            {
                FormGroups.DrawAttributeGroup(gui, "Direct", "direct", FormGroupKind.Box, true, [field], context);
            }
        }

        harness.Frame(Draw);
        harness.Frame(Draw);

        Assert.NotNull(Find(harness.Gui, "direct/head"));
        Assert.NotNull(Find(harness.Gui, "direct/f0"));
    }

    [Fact]
    public void HiddenGroupHasNoHeadingAndKeepsItsFoldState()
    {
        using var harness = new FrameHarness(800, 1200);
        var target = new ConditionalGroup();
        var context = new FormRenderContext();
        void Draw(Gui gui) => gui.Form(FormBuilder.Build(target), "settings", context);

        harness.Frame(Draw);
        Assert.Null(Find(harness.Gui, "settings/s0/group1/head"));
        target.ShowOptions = true;
        harness.Frame(Draw);
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "settings/s0/group1/head/label")!));
        target.ShowOptions = false;
        harness.Frame(Draw);
        target.ShowOptions = true;
        harness.Frame(Draw);
        Assert.Contains("settings/s0/group1", context.Collapsed);
        Assert.Null(Find(harness.Gui, "settings/s0/group1/body"));
    }

    [Fact]
    public void FoldoutTakesPrecedenceRegardlessOfFieldOrder()
    {
        using var harness = new FrameHarness(800, 1200);
        harness.Frame(static gui => gui.Form(FormBuilder.Build(new MixedGroups()), "settings", new FormRenderContext()));

        Assert.NotNull(Find(harness.Gui, "settings/s0/group0/f0"));
        Assert.Null(Find(harness.Gui, "settings/s0/group0/f1"));
        Assert.NotNull(Find(harness.Gui, "settings/s0/group0/group1/head/label"));
        Assert.NotNull(Find(harness.Gui, "settings/s0/group0/group1/f0"));
    }

    [Fact]
    public void NestingDepthGrowsPerCompartmentAndStaysStableAcrossPasses()
    {
        var seen = new Dictionary<string, int>();
        var drawers = new FormDrawers();
        using var _ = drawers.Add(static field => field.ValueType == typeof(int), new DepthProbe(seen));
        var target = new Outer();

        Render(new FormRenderContext { Drawers = drawers }, Field(target, nameof(Outer.Top)),
            Field(target, nameof(Outer.Middle)));

        Assert.Equal(0, seen[nameof(Outer.Top)]);
        Assert.Equal(1, seen[nameof(Middle.Level)]);
        Assert.Equal(2, seen[nameof(Inner.Deep)]);
    }

    [Fact]
    public void CompartmentFillAlternatesWithDepth()
    {
        var background = Color.FromArgb(255, 242, 242, 242);
        var ink = Color.Black;

        Assert.NotEqual(background, FormGroups.CompartmentFill(background, ink, 0));
        Assert.NotEqual(FormGroups.CompartmentFill(background, ink, 0), FormGroups.CompartmentFill(background, ink, 1));
        Assert.Equal(FormGroups.CompartmentFill(background, ink, 0), FormGroups.CompartmentFill(background, ink, 2));
    }

    [Fact]
    public void NestedObjectsInCollectionEntriesGetCompartments()
    {
        var gui = Render(new FormRenderContext(), Field(new Outer(), nameof(Outer.Items)));

        Assert.NotNull(Find(gui, "f0/entry0/box"));
    }

    [Fact]
    public void PagingSlicesClampsAndCanBeTurnedOff()
    {
        var settings = new ListDrawerSettingsAttribute();
        var pages = new Dictionary<string, int> { ["late"] = 9 };

        Assert.Equal(new FormGroups.PageView(0, 4, 0, 10), FormGroups.Paging(40, settings, pages, "x"));
        Assert.Equal(new FormGroups.PageView(3, 4, 30, 40), FormGroups.Paging(40, settings, pages, "late"));
        Assert.Equal(new FormGroups.PageView(0, 1, 0, 0), FormGroups.Paging(0, settings, pages, "x"));
        Assert.Equal(new FormGroups.PageView(0, 1, 0, 40),
            FormGroups.Paging(40, new ListDrawerSettingsAttribute { ShowPaging = false }, pages, "x"));
        Assert.Equal(new FormGroups.PageView(0, 40, 0, 1),
            FormGroups.Paging(40, new ListDrawerSettingsAttribute { NumberOfItemsPerPage = 0 }, pages, "x"));
    }

    [Fact]
    public void PageButtonsTurnPagesOnePerClick()
    {
        using var harness = new FrameHarness(800, 1200);
        var context = new FormRenderContext();
        var field = Field(new Lists(), nameof(Lists.Many));
        void Draw(Gui gui) => gui.FormField(field, "many", context);

        harness.Frame(Draw);
        Assert.NotNull(Find(harness.Gui, "many/entry9"));
        Assert.Null(Find(harness.Gui, "many/entry10"));

        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "many/next")!));
        harness.Frame(Draw);
        Assert.Equal(1, context.Pages["many"]);
        Assert.NotNull(Find(harness.Gui, "many/entry10"));

        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "many/prev")!));
        Assert.Equal(0, context.Pages["many"]);
    }

    [Fact]
    public void AddingFollowsTheNewEntryToTheLastPage()
    {
        using var harness = new FrameHarness(800, 1200);
        var target = new Lists();
        var context = new FormRenderContext();
        var field = Field(target, nameof(Lists.Many));
        void Draw(Gui gui) => gui.FormField(field, "many", context);

        harness.Frame(Draw);
        harness.Click(Draw, FrameHarness.Center(Find(harness.Gui, "many/add")!));

        Assert.Equal(41, target.Many.Count);
        Assert.Equal(4, context.Pages["many"]);
    }

    [Fact]
    public void ListEntriesHideIndexLabelsUnlessAskedDictionariesKeepKeys()
    {
        var target = new Lists();
        var gui = Render(new FormRenderContext(), Field(target, nameof(Lists.Words)), Field(target, nameof(Lists.Labelled)),
            Field(target, nameof(Lists.Scores)));

        Assert.NotNull(Find(gui, "f0/entry0/value"));
        Assert.Null(Find(gui, "f0/entry0/label"));
        Assert.NotNull(Find(gui, "f1/entry0/label"));
        Assert.NotNull(Find(gui, "f2/entry0/label"));
    }

    [Fact]
    public void DragHandlesAppearOnlyOnReorderableCollections()
    {
        var target = new Lists();
        var gui = Render(new FormRenderContext(), Field(target, nameof(Lists.Words)), Field(target, nameof(Lists.Fixed)),
            Field(target, nameof(Lists.Scores)));

        Assert.NotNull(Find(gui, "f0/entry0/handle"));
        Assert.Null(Find(gui, "f1/entry0/handle"));
        Assert.Null(Find(gui, "f2/entry0/handle"));

        var frozen = Render(new FormRenderContext(),
            FormField.ForMember(typeof(Lists).GetProperty(nameof(Lists.Words))!, target,
                new FormOptions { ReadOnly = true }));
        Assert.Null(Find(frozen, "f0/entry0/handle"));
    }

    [Fact]
    public void DraggingAnEntryOntoAnotherMovesItOnce()
    {
        using var harness = new FrameHarness(800, 1200);
        var target = new Lists();
        var notified = new List<object>();
        var field = FormField.ForMember(typeof(Lists).GetProperty(nameof(Lists.Words))!, target,
            new FormOptions { MutationNotifier = notified.Add });
        void Draw(Gui gui) => gui.FormField(field, "words");

        harness.Frame(Draw);
        DragTo(harness, Draw, Find(harness.Gui, "words/entry0/handle")!, Find(harness.Gui, "words/entry2")!);

        Assert.Equal(["b", "c", "a"], target.Words);
        Assert.Single(notified);
    }

    [Fact]
    public void EntriesNeverMoveAcrossCollections()
    {
        using var harness = new FrameHarness(800, 1200);
        var target = new Lists();
        var words = Field(target, nameof(Lists.Words));
        var others = Field(target, nameof(Lists.Others));
        void Draw(Gui gui)
        {
            using (gui.Node(-1, -1, "root").ExpandWidth().Direction(Axis.Vertical).Enter())
            {
                gui.FormField(words, "words");
                gui.FormField(others, "others");
            }
        }

        harness.Frame(Draw);
        DragTo(harness, Draw, Find(harness.Gui, "words/entry0/handle")!, Find(harness.Gui, "others/entry1")!);

        Assert.Equal(["a", "b", "c"], target.Words);
        Assert.Equal(["x", "y"], target.Others);
    }

    static void DragTo(FrameHarness harness, Action<Gui> draw, LayoutNode from, LayoutNode to)
    {
        var start = FrameHarness.Center(from);
        var end = FrameHarness.Center(to);
        harness.Input.MoveTo(start);
        harness.Input.PressButton();
        harness.Frame(draw);
        for (var step = 1; step <= 6; step++)
        {
            harness.Input.MoveTo(Vector2.Lerp(start, end, step / 6f));
            harness.Frame(draw);
        }

        harness.Input.ReleaseButton();
        for (var i = 0; i < 3; i++)
        {
            harness.Frame(draw);
        }
    }

    sealed class Lists
    {
        public List<int> Many { get; set; } = [.. Enumerable.Range(0, 40)];
        public List<string> Words { get; set; } = ["a", "b", "c"];
        public List<string> Others { get; set; } = ["x", "y"];
        [ListDrawerSettings(ShowIndexLabels = true)] public List<int> Labelled { get; set; } = [1];
        [ListDrawerSettings(DraggableItems = false)] public List<int> Fixed { get; set; } = [1];
        public Dictionary<string, int> Scores { get; set; } = new() { ["one"] = 1 };
    }

    sealed class GroupedSettings
    {
        [FoldoutGroup("Audio")] public float Volume { get; set; } = 0.5f;
        public bool Unrelated { get; set; }
        [FoldoutGroup("Audio")] public bool Muted { get; set; }
        [BoxGroup("Display")] public int Width { get; set; } = 1280;
    }

    sealed class NestedLayout
    {
        [BoxGroup("Settings"), FoldoutGroup("Advanced")]
        public int Value { get; set; }
    }

    sealed class VarietySettings
    {
        [TabGroup("Pages/General")] public int Tab { get; set; }
        [HorizontalGroup("Row")] public int Horizontal { get; set; }
        [VerticalGroup("Stack")] public int Vertical { get; set; }
        [ColumnGroup("Column A")] public int Column { get; set; }
        [TitleGroup("Details")] public int Title { get; set; }
        [ToggleGroup(nameof(Enabled))] public int Toggle { get; set; }
        public bool Enabled { get; set; }
        [ButtonGroup("Actions")] public int Action { get; set; }
    }

    sealed class NonBooleanToggleSettings
    {
        [ToggleGroup(nameof(Number))] public int NumberGroup { get; set; }
        public int Number { get; set; }
    }

    sealed class MissingToggleSettings
    {
        [ToggleGroup("Missing")] public int Value { get; set; }
    }

    class ToggleBaseSettings
    {
        public bool IsEnabled { get; set; }
    }

    sealed class InheritedToggleSettings : ToggleBaseSettings
    {
        [ToggleGroup(nameof(IsEnabled))] public int Value { get; set; }
    }

    sealed class HorizontalSettings
    {
        [HorizontalGroup("Row")] public int First { get; set; }
        [HorizontalGroup("Row")] public int Second { get; set; }
    }

    sealed class TabSettings
    {
        [TabGroup("Pages/General")] public int General { get; set; }
        [TabGroup("Pages/Audio")] public int Audio { get; set; }
    }

    sealed class DynamicGroupSettings
    {
        public string GroupTitle { get; set; } = "Initial title";
        [FoldoutGroup("$GroupTitle", expanded: false)] public int First { get; set; }
        [FoldoutGroup("$GroupTitle", expanded: false)] public int Second { get; set; }
    }

    sealed class MissingDynamicTitleSettings
    {
        [FoldoutGroup("$Absent")] public int Value { get; set; }
    }

    sealed class VectorSettings
    {
        public Vector2 Offset { get; set; } = new(1, 2);
    }

    sealed class SuffixSettings
    {
        [SuffixLabel("m/s")] public float Speed { get; set; } = 4.5f;
    }

    sealed class NestedGroups
    {
        public GroupOptions Options { get; set; } = new();
    }

    sealed class ConditionalGroup
    {
        public bool ShowOptions { get; set; }
        [ShowIf(nameof(ShowOptions)), FoldoutGroup("Options")] public int Value { get; set; }
    }

    sealed class MixedGroups
    {
        [BoxGroup("Settings")] public int First { get; set; }
        [BoxGroup("Settings"), FoldoutGroup("Advanced")] public int Second { get; set; }
    }

    sealed class GroupOptions
    {
        [FoldoutGroup("Rendering")] public bool VSync { get; set; } = true;
        [FoldoutGroup("Rendering")] public int Frames { get; set; } = 60;
    }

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

    static FormField Field(object target, string name) =>
        FormField.ForMember(target.GetType().GetMember(name)[0], target);

    static LayoutNode? Find(Gui gui, string id) => Walk(gui.RootNode!).FirstOrDefault(node => node.Id == id);

    static IEnumerable<LayoutNode> Walk(LayoutNode node) => node.Children.SelectMany(Walk).Prepend(node);

    sealed class Inner
    {
        public int Deep { get; set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Middle
    {
        public int Level { get; set; }
        public Inner Inner { get; set; } = new();
    }

    sealed class Outer
    {
        public int Top { get; set; }
        public Middle Middle { get; set; } = new();
        public List<Inner> Items { get; set; } = [new()];
    }

    sealed class DepthProbe(Dictionary<string, int> seen) : IPropertyDrawer
    {
        public void Draw(Gui gui, FormField field, string id, FormRenderContext context) =>
            seen[field.Name] = new FormStyle(gui).Depth;

        public bool DrawValue(Gui gui, FormField field, string id, FormRenderContext context) => false;
    }
}
