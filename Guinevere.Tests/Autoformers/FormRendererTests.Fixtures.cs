using Autoformers;
using Guinevere.Tests.Mocks;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public partial class FormRendererTests
{
    static void Drag(FrameHarness harness, Action<Gui> draw, Vector2 from, float dx)
    {
        harness.Input.MoveTo(from);
        harness.Input.PressButton();
        harness.Frame(draw);
        for (var i = 1; i <= 4; i++)
        {
            harness.Input.MoveTo(from + new Vector2(dx * i / 4f, 0));
            harness.Frame(draw);
        }

        harness.Input.ReleaseButton();
        harness.Frame(draw);
    }

    static Gui Render(FormRenderContext context, params FormField[] fields) => Render(context, false, fields);

    static Gui Render(FormRenderContext context, bool editorOnly, params FormField[] fields)
    {
        var harness = new FrameHarness(800, 1200);
        void Draw(Gui gui)
        {
            using (gui.Node(-1, -1, "root").ExpandWidth().Direction(Axis.Vertical).Enter())
            {
                for (var i = 0; i < fields.Length; i++)
                {
                    if (editorOnly)
                    {
                        gui.FormFieldEditor(fields[i], $"f{i}", context);
                    }
                    else
                    {
                        gui.FormField(fields[i], $"f{i}", context);
                    }
                }
            }
        }

        harness.Frame(Draw);
        return harness.Gui;
    }

    static FormField Field(object target, string name, FormOptions? options = null) =>
        FormField.ForMember(target.GetType().GetMember(name)[0], target, options);

    static LayoutNode? Find(Gui gui, string id) => Walk(gui.RootNode!).FirstOrDefault(node => node.Id == id);

    static IEnumerable<LayoutNode> Walk(LayoutNode node) =>
        node.Children.SelectMany(Walk).Prepend(node);

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    enum Mode
    {
        Slow,
        [EnumLabel("Fast Mode")] Fast,
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    struct Bounds
    {
        public int Low { get; set; }
        public int High { get; set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Inner
    {
        public int Value { get; set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Named
    {
        public string Name { get; set; } = "";
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Broken
    {
        public string Name => throw new InvalidOperationException();
    }

    sealed class SpacedSettings
    {
        [PropertySpace(11, 7)] public int First { get; set; }
        [PropertySpace(-5)] public int Overlap { get; set; }
        [Indent(12)] public int Indented { get; set; }
        [InfoBox("This callout explains the field.", InfoBoxType.Warning)] public int Advised { get; set; }
    }

    sealed class InlineActionSettings
    {
        [InlineButton(nameof(Reset), "Reset count", Icon = "+")]
        [InlineButton(nameof(Reset))]
        public int Count { get; set; }

        [InlineButton(nameof(Reset))]
        public int Locked { get; set; }

        public int Resets { get; private set; }

        void Reset() => Resets++;
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Settings
    {
        public bool Enabled { get; set; }
        public int Count { get; set; }
        public byte Small { get; set; }
        public Mode Mode { get; set; }
        public string Title { get; set; } = "t";
        public List<string> Names { get; set; } = ["a", "b"];
        public Inner Inner { get; set; } = new();
        public Bounds Range { get; set; }
        public Vector2 Flat { get; set; }
        public Vector3 Position { get; set; }
        public Vector4 Spatial { get; set; }
        public Color Tint { get; set; } = Color.White;
        [Range(0, 1), Tooltip("Loudness")] public float Volume { get; set; }
        [ReadOnly] public int Locked { get; set; } = 3;
        public int Resets;

        [Button] public void Reset() => Resets++;
    }

    sealed class Recording : IPropertyDrawer
    {
        public List<string> Drawn { get; } = [];
        public List<string> ValuesDrawn { get; } = [];

        public void Draw(Gui gui, FormField field, string id, FormRenderContext context) => Drawn.Add(field.Name);

        public bool DrawValue(Gui gui, FormField field, string id, FormRenderContext context)
        {
            ValuesDrawn.Add(field.Name);
            return false;
        }
    }

    sealed class Writing(int value) : IPropertyDrawer
    {
        public void Draw(Gui gui, FormField field, string id, FormRenderContext context)
        {
            if (gui.Pass == Pass.Pass2Render)
            {
                field.SetValue(value);
            }
        }

        public bool DrawValue(Gui gui, FormField field, string id, FormRenderContext context) => false;
    }

    sealed class Decorating(string name, int order, List<string> calls) : IAttributeDrawer
    {
        public int Order => order;

        public void Draw(Gui gui, FormField field, Attribute attribute, string id, FormRenderContext context,
            Action next)
        {
            calls.Add(name);
            next();
        }
    }
}
