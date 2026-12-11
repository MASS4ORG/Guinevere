namespace Guinevere;

public static partial class TextEditor
{
    static bool HandleVisualMovement(Gui gui, TextEditState state, bool extend, bool word, float fontSize,
        string? displayText)
    {
        var text = displayText ?? state.Text;
        if (!Meziantou.Framework.UnicodeBidi.MayRequireBidi(text)
            && gui.CurrentNodeScope.Get<LayoutNodeScopeTextLayout>().Value.Direction != TextDirection.RightToLeft)
        {
            return false;
        }

        var right = gui.Input.IsKeyPressed(KeyboardKey.Right);
        if (!right && !gui.Input.IsKeyPressed(KeyboardKey.Left))
        {
            return HandleVisualLineMovement(gui, state, extend, fontSize, text);
        }

        var layout = gui.LayoutPlainText(text, size: fontSize);
        if (word)
        {
            MoveVisualWord(layout, state, right, extend);
            return true;
        }

        if (!extend && state.HasSelection)
        {
            state.MoveTo(VisualSelectionEdge(layout, state, right), false);
        }
        else
        {
            MoveVisual(layout, state, right, extend);
        }
        return true;
    }

    static bool HandleVisualLineMovement(Gui gui, TextEditState state, bool extend, float fontSize, string text)
    {
        var down = gui.Input.IsKeyPressed(KeyboardKey.Down);
        if (!down && !gui.Input.IsKeyPressed(KeyboardKey.Up))
        {
            return false;
        }

        var layout = gui.LayoutPlainText(text, size: fontSize);
        var caret = new TextCaret(state.CursorPosition, state.CaretTrailing);
        if (layout.VerticalCaret(caret, down) is not { } position)
        {
            return false;
        }

        state.MoveTo(position, extend);
        return true;
    }

    internal static TextCaret VisualWordOffset(TextLayout layout, TextEditState state, bool right)
    {
        var (start, forward) = layout.VisualWordStart(state.Caret, right);
        var offset = forward ? UnicodeTextBoundaries.WordRight(state.Text, start.Offset)
            : UnicodeTextBoundaries.WordLeft(state.Text, start.Offset);
        return new TextCaret(offset, forward);
    }

    internal static void MoveVisualWord(TextLayout layout, TextEditState state, bool right, bool extend)
    {
        var target = VisualWordOffset(layout, state, right);
        if (extend && !state.HasSelection)
        {
            var (anchor, _) = layout.VisualWordStart(state.Caret, right);
            state.SelectionAnchor = anchor.Offset;
            state.AnchorTrailing = anchor.Trailing;
        }

        state.MoveTo(target, extend);
    }

    internal static TextCaret VisualSelectionEdge(TextLayout layout, TextEditState state, bool right)
    {
        var rects = layout.RangeBounds(state.SelectionStart, state.SelectionEnd);
        if (rects.Count == 0)
        {
            return state.Caret;
        }

        var edge = right ? rects[^1] : rects[0];
        var x = right ? edge.X + edge.W - 0.01f : edge.X + 0.01f;
        return layout.CaretAt(new Vector2(x, edge.Y));
    }

    internal static void MoveVisual(TextLayout layout, TextEditState state, bool right, bool extend)
    {
        if (extend && !state.HasSelection)
        {
            var bounds = layout.CaretBounds(state.Caret);
            var anchor = layout.CaretAt(new Vector2(bounds.X + (right ? 0.01f : -0.01f), bounds.Y));
            state.SelectionAnchor = anchor.Offset;
            state.AnchorTrailing = anchor.Trailing;
        }

        var target = layout.MoveCaretVisual(state.Caret, right);
        if (extend && state.HasSelection)
        {
            var anchor = layout.CaretBounds(state.Anchor);
            var destination = layout.CaretBounds(target);
            if (Math.Abs(anchor.X - destination.X) < 0.01f && Math.Abs(anchor.Y - destination.Y) < 0.01f)
            {
                target = state.Anchor;
            }
        }

        state.MoveTo(target, extend);
    }

}
