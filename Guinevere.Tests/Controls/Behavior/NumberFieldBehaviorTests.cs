using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Controls.Behavior;

/// <summary>Covers the headless numeric field model without any Excalibur control.</summary>
public class NumberFieldBehaviorTests
{
    sealed class Field
    {
        public readonly NumberFieldBehavior Behavior = new();
        public readonly FrameHarness Harness = new();
        public double Value = 5;
        public bool Enabled = true;

        public void Frame() => Harness.Frame(Draw);

        public void Focus()
        {
            Frame();
            Harness.Click(Draw, new Vector2(20, 15));
            Frame();
            Frame();
        }

        void Draw(Gui gui)
        {
            using (gui.Node(100, 30, "number").Enter())
            {
                Behavior.BeginFrame(gui);
                Behavior.Sync(Value, "0.##", mixed: false);
                Value = Behavior.Update(gui, gui.GetInteractable(), Value, 0, 10, "0.##", 14f, Enabled);
            }
        }
    }

    [Theory]
    [InlineData("12.5", true, 12.5)]
    [InlineData("  -3 ", true, -3)]
    [InlineData("1e2", true, 100)]
    [InlineData("1,5", false, 0)]
    [InlineData("abc", false, 0)]
    [InlineData("", false, 0)]
    [InlineData(null, false, 0)]
    [InlineData("NaN", false, 0)]
    [InlineData("Infinity", false, 0)]
    public void ParsesFiniteInvariantNumbersOnly(string? text, bool valid, double expected)
    {
        Assert.Equal(valid, NumberFieldBehavior.TryParse(text, out var number));
        Assert.Equal(expected, valid ? number : 0, 6);
    }

    [Fact]
    public void FormatsWithTheInvariantCulture()
    {
        Assert.Equal("1.5", NumberFieldBehavior.Format(1.5, "0.##"));
        Assert.Equal("2", NumberFieldBehavior.Format(2.001, "0.##"));
    }

    [Fact]
    public void OrderSwapsAnInvertedRange()
    {
        Assert.Equal((1d, 4d), NumberFieldBehavior.Order(4, 1));
        Assert.Equal((1d, 4d), NumberFieldBehavior.Order(1, 4));
    }

    [Fact]
    public void SyncShowsTheFormattedValueOnlyWhenItChanges()
    {
        var behavior = new NumberFieldBehavior();

        behavior.Sync(2.5, "0.##", mixed: false);
        Assert.Equal("2.5", behavior.Buffer.Text);
        Assert.Equal(3, behavior.Buffer.CursorPosition);

        behavior.Buffer.Text = "typing";
        behavior.Sync(2.5, "0.##", mixed: false);
        Assert.Equal("typing", behavior.Buffer.Text);

        behavior.Sync(2.5, "0.##", mixed: true);
        Assert.Equal("", behavior.Buffer.Text);
    }

    [Theory]
    [InlineData("7.5", 7.5, true)]
    [InlineData("99", 10, true)]
    [InlineData("-4", 0, true)]
    [InlineData("oops", 5, false)]
    public void CommitClampsValidTextAndRevertsInvalidText(string text, double expected, bool committed)
    {
        var behavior = new NumberFieldBehavior();
        behavior.Buffer.Text = text;

        var value = behavior.Commit(5, 0, 10, "0.##");

        Assert.Equal(expected, value, 6);
        Assert.Equal(committed, behavior.Committed);
        Assert.Equal(NumberFieldBehavior.Format(expected, "0.##"), behavior.Buffer.Text);
    }

    [Fact]
    public void SelectByClicksPlacesTheCaretSelectsAWordOrSelectsAll()
    {
        var behavior = new NumberFieldBehavior();
        behavior.Buffer.SetValue("12.5 abc");

        behavior.SelectByClicks(1, 2);
        Assert.False(behavior.Buffer.HasSelection);
        Assert.Equal(2, behavior.Buffer.CursorPosition);

        behavior.SelectByClicks(2, 7);
        Assert.Equal("abc", behavior.Buffer.SelectedText);

        behavior.SelectByClicks(3, 0);
        Assert.Equal("12.5 abc", behavior.Buffer.SelectedText);
    }

    [Fact]
    public void ADisabledFieldIgnoresInputAndClampsItsValue()
    {
        var field = new Field { Value = 50, Enabled = false };

        field.Frame();
        field.Frame();

        Assert.Equal(10, field.Value, 6);
        Assert.False(field.Behavior.Buffer.IsFocused);
    }

    [Fact]
    public void ClickingFocusesTheFieldForEditing()
    {
        var field = new Field();

        field.Focus();

        Assert.True(field.Behavior.Buffer.IsFocused);
        Assert.False(field.Behavior.Committed);
        Assert.Equal(5, field.Value, 6);
    }

    [Fact]
    public void EnterCommitsTheTypedNumberAndReleasesFocus()
    {
        var field = new Field();
        field.Focus();
        field.Behavior.Buffer.Text = "7.5";

        field.Harness.Input.PressKey(KeyboardKey.Enter);
        field.Frame();

        Assert.Equal(7.5, field.Value, 6);
        Assert.True(field.Behavior.Committed);
        Assert.False(field.Behavior.Buffer.IsFocused);
    }

    [Fact]
    public void EnterOnInvalidTextRestoresTheValueWithoutCommitting()
    {
        var field = new Field();
        field.Focus();
        field.Behavior.Buffer.Text = "abc";

        field.Harness.Input.PressKey(KeyboardKey.Enter);
        field.Frame();

        Assert.Equal(5, field.Value, 6);
        Assert.False(field.Behavior.Committed);
        Assert.Equal("5", field.Behavior.Buffer.Text);
    }

    [Fact]
    public void LosingFocusCommitsTheTypedNumber()
    {
        var field = new Field();
        field.Focus();
        field.Behavior.Buffer.Text = "3";

        field.Harness.Gui.Focus.ClearFocus();
        field.Frame();

        Assert.Equal(3, field.Value, 6);
        Assert.True(field.Behavior.Committed);
    }

    [Fact]
    public void CommittedClearsAtTheNextRenderPass()
    {
        var field = new Field();
        field.Focus();
        field.Behavior.Buffer.Text = "4";
        field.Harness.Input.PressKey(KeyboardKey.Enter);
        field.Frame();
        Assert.True(field.Behavior.Committed);

        field.Harness.Input.ReleaseKey(KeyboardKey.Enter);
        field.Frame();

        Assert.False(field.Behavior.Committed);
    }
}
