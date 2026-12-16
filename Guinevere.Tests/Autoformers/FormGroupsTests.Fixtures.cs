using Autoformers;
using Guinevere.Tests.Mocks;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public partial class FormGroupsTests
{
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

    sealed class PathGroups
    {
        [HorizontalGroup("Split")] public int Anchor { get; set; }
        [VerticalGroup("Split/Left"), BoxGroup("Split/Left/Options")] public int Field { get; set; }
        [VerticalGroup("Split/Right"), ButtonGroup("Split/Right/Actions"), Button("Run")]
        void Run() { }
    }

    sealed class ActionOnlySettings
    {
        [BoxGroup("Actions"), Button] void Run() { }
    }

    sealed class DefaultButtonGroups
    {
        [ButtonGroup] void First() { }
        [ButtonGroup] void Second() { }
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

    sealed class ToggleControllerMemberSettings
    {
        [ToggleGroup(nameof(Enabled), "$GroupTitle")] public bool Enabled { get; set; }
        public string GroupTitle { get; set; } = "Controller title";
        [ToggleGroup(nameof(Enabled))] public int Value { get; set; }
    }

    sealed class ToggleTitleSettings
    {
        [ToggleGroup(nameof(Enabled), "$GroupTitle")] public bool Enabled { get; set; }
        public string GroupTitle { get; set; } = "";
        [ToggleGroup(nameof(Enabled))] public int Value { get; set; }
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

    sealed class UnnamedGroups
    {
        [BoxGroup] public int A { get; set; }
        [BoxGroup] public int B { get; set; }
        [HorizontalGroup] public int C { get; set; }
        [HorizontalGroup] public int D { get; set; }
    }

    sealed class UnnamedBoxButtons
    {
        [BoxGroup, Button] void First() { }
        [BoxGroup, Button] void Second() { }
    }

    sealed class TitledRow
    {
        [HorizontalGroup(Title = "Heading")] public int First { get; set; }
    }

    sealed class HorizontalLimits
    {
        [HorizontalGroup("Row", LabelWidth = 140f, PaddingLeft = 12f, PaddingRight = 0.1f)]
        public int First { get; set; }
        [HorizontalGroup("Row")] public int Second { get; set; }
        [HorizontalGroup("Capped", MaxWidth = 300f)] public int Third { get; set; }
        [HorizontalGroup("Floored", Width = 50f, MinWidth = 300f)] public int Fourth { get; set; }
    }

    sealed class NamedGroupArguments
    {
        [BoxGroup("Box", ShowLabel = false, CenterLabel = true, LabelText = "Shown")] public int Boxed { get; set; }
        [HorizontalGroup("Row", Width = 0.5f, MarginLeft = 10f, Gap = 6f, Title = "Heading")] public int Row { get; set; }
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
