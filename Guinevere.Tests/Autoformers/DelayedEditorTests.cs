using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>
/// Covers <c>[Delayed]</c>: string, text area, number and vector editors write only once the user confirms with Enter
/// or moves focus elsewhere.
/// </summary>
public class DelayedEditorTests
{
    [Fact]
    public void TextCommitsWhenFocusMovesAway()
    {
        using var harness = new FrameHarness(600, 300);
        var model = new Model();
        var notifications = new List<object>();
        var draw = Draw(model, nameof(Model.Name), notifications);

        TypeInto(harness, draw, "name/text", "typed");
        Assert.Equal(string.Empty, model.Name);

        harness.Click(draw, Find(harness.Gui.RootNode!, "other/text")!.Rect.Center);

        Assert.Equal("typed", model.Name);
        Assert.Single(notifications);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TextCommitsWhenTabMovesFocus(bool shift)
    {
        using var harness = new FrameHarness(600, 300);
        var model = new Model();
        var draw = Draw(model, nameof(Model.Name));
        TypeInto(harness, draw, "name/text", "typed");
        if (shift)
        {
            harness.Input.PressKey(KeyboardKey.LeftShift);
        }

        harness.Input.PressKey(KeyboardKey.Tab);
        harness.Frame(draw);
        harness.Input.ReleaseKey(KeyboardKey.Tab);
        harness.Frame(draw);
        Assert.Equal("typed", model.Name);
    }

    [Fact]
    public void NumberCommitsOnKeypadEnter()
    {
        using var harness = new FrameHarness(600, 300);
        var model = new Model { Count = 2 };
        var draw = Draw(model, nameof(Model.Count));
        SelectAllAndType(harness, draw, "name/num", "7");
        harness.Input.PressKey(KeyboardKey.KeyPadEnter);
        harness.Frame(draw);
        Assert.Equal(7, model.Count);
    }

    [Fact]
    public void TextAreaCommitsWhenFocusMovesAway()
    {
        using var harness = new FrameHarness(600, 400);
        var model = new Model();
        var draw = Draw(model, nameof(Model.Notes));

        TypeInto(harness, draw, "name/text", "typed");
        Assert.Equal(string.Empty, model.Notes);

        harness.Click(draw, Find(harness.Gui.RootNode!, "other/text")!.Rect.Center);

        Assert.Equal("typed", model.Notes);
    }

    [Fact]
    public void ConfirmingWithEnterAndLeavingCommitsOnce()
    {
        using var harness = new FrameHarness(600, 300);
        var model = new Model();
        var notifications = new List<object>();
        var draw = Draw(model, nameof(Model.Name), notifications);

        TypeInto(harness, draw, "name/text", "typed");
        harness.Input.PressKey(KeyboardKey.Enter);
        harness.Frame(draw);
        harness.Click(draw, Find(harness.Gui.RootNode!, "other/text")!.Rect.Center);

        Assert.Equal("typed", model.Name);
        Assert.Single(notifications);
    }

    [Fact]
    public void NumberCommitsWhenFocusMovesAway()
    {
        using var harness = new FrameHarness(600, 300);
        var model = new Model { Count = 2 };
        var draw = Draw(model, nameof(Model.Count));

        SelectAllAndType(harness, draw, "name/num", "7");
        Assert.Equal(2, model.Count);

        harness.Click(draw, Find(harness.Gui.RootNode!, "other/text")!.Rect.Center);

        Assert.Equal(7, model.Count);
    }

    [Fact]
    public void VectorAxesCommitOnEnterAndOnBlur()
    {
        using var harness = new FrameHarness(600, 300);
        var model = new Model { Offset = new Vector2(1, 2) };
        var notifications = new List<object>();
        var draw = Draw(model, nameof(Model.Offset), notifications);

        SelectAllAndType(harness, draw, "name/a0", "5");
        Assert.Equal(new Vector2(1, 2), model.Offset);
        harness.Input.PressKey(KeyboardKey.Enter);
        harness.Frame(draw);
        Assert.Equal(new Vector2(5, 2), model.Offset);

        SelectAllAndType(harness, draw, "name/a1", "9");
        Assert.Equal(new Vector2(5, 2), model.Offset);
        harness.Click(draw, Find(harness.Gui.RootNode!, "other/text")!.Rect.Center);

        Assert.Equal(new Vector2(5, 9), model.Offset);
        Assert.Equal(2, notifications.Count);
    }

    [Fact]
    public void UndelayedVectorsStillWriteAsTheyChange()
    {
        using var harness = new FrameHarness(600, 300);
        var model = new Model { Plain = new Vector2(1, 2) };
        var draw = Draw(model, nameof(Model.Plain));

        SelectAllAndType(harness, draw, "name/a0", "5");
        harness.Input.PressKey(KeyboardKey.Enter);
        harness.Frame(draw);

        Assert.Equal(new Vector2(5, 2), model.Plain);
    }

    static Action<Gui> Draw(Model model, string member, List<object>? notifications = null)
    {
        var options = new FormOptions { MutationNotifier = notifications is null ? null : notifications.Add };
        var edited = FormField.ForMember(typeof(Model).GetProperty(member)!, model, options);
        var other = FormField.ForMember(typeof(Model).GetProperty(nameof(Model.Other))!, model);
        return gui =>
        {
            gui.FormField(edited, "name");
            gui.FormField(other, "other");
        };
    }

    static void TypeInto(FrameHarness harness, Action<Gui> draw, string id, string text)
    {
        harness.Frame(draw);
        harness.Click(draw, Find(harness.Gui.RootNode!, id)!.Rect.Center);
        harness.Input.TypeText(text);
        harness.Frame(draw);
    }

    static void SelectAllAndType(FrameHarness harness, Action<Gui> draw, string id, string text)
    {
        harness.Frame(draw);
        harness.Click(draw, Find(harness.Gui.RootNode!, id)!.Rect.Center);
        harness.Input.PressKey(KeyboardKey.LeftControl);
        harness.Input.PressKey(KeyboardKey.A);
        harness.Frame(draw);
        harness.Input.ReleaseKey(KeyboardKey.A);
        harness.Input.ReleaseKey(KeyboardKey.LeftControl);
        harness.Input.TypeText(text);
        harness.Frame(draw);
    }

    static LayoutNode? Find(LayoutNode node, string id) => node.Id == id ? node
        : node.Children.Select(child => Find(child, id)).FirstOrDefault(static child => child is not null);

    sealed class Model
    {
        [Delayed] public string Name { get; set; } = string.Empty;
        [Delayed, TextArea] public string Notes { get; set; } = string.Empty;
        [Delayed] public int Count { get; set; }
        [Delayed] public Vector2 Offset { get; set; }
        public Vector2 Plain { get; set; }
        public string Other { get; set; } = string.Empty;
    }
}
