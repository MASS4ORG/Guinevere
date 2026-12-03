using System.Runtime.CompilerServices;

namespace Guinevere;

public static partial class ControlsExtensions
{
    static readonly string[] NumberClass = ["number"];

    /// <summary>
    /// A numeric text input. A click places the caret and opens keyboard editing, which commits on Enter or on focus
    /// loss. Invalid text reverts to the previous value, and everything stays clamped to
    /// [<paramref name="min"/>, <paramref name="max"/>]. Text is left-aligned unless the sheet's
    /// <c>align-items</c> or the returned node's <c>AlignContentX</c> says otherwise, and clipped to the box.
    /// </summary>
    /// <param name="gui">The GUI context.</param>
    /// <param name="value">The number the field edits; clamped into [<paramref name="min"/>, <paramref name="max"/>].</param>
    /// <param name="step">Units per pixel of horizontal drag; vertical drag uses the same step.</param>
    /// <param name="min">Lower bound on the value, applied to scrubbing and to committed text.</param>
    /// <param name="max">Upper bound on the value, applied to scrubbing and to committed text.</param>
    /// <param name="format">Format applied when echoing numbers back into the field (for example "0.##").</param>
    /// <param name="dragSensitivity">Multiplier on the drag distance, letting one-step span several pixels.</param>
    /// <param name="mixed">Shows a dash until the user enters a shared value.</param>
    /// <param name="enabled">Whether the field responds to input.</param>
    /// <param name="classes">Extra classes for the sheet; the field is styled as <c>input.number</c>.</param>
    /// <param name="id">Optional stable id; two numeric fields on the same frame must not share one.</param>
    /// <param name="filePath">Compiler-supplied; do not pass.</param>
    /// <param name="lineNumber">Compiler-supplied; do not pass.</param>
    /// <returns>
    /// The field's node: <see cref="LayoutNode.Changed"/> when the value changed, <see cref="LayoutNode.Submitted"/>
    /// when the user committed a valid number; as a <c>bool</c> either one.
    /// </returns>
    [PublicAPI]
    public static ControlNode NumberField(this Gui gui, ref double value,
        double step = 1.0, double min = double.MinValue, double max = double.MaxValue, string format = "0.##",
        double dragSensitivity = 1.0, bool mixed = false, bool enabled = true,
        IReadOnlyList<string>? classes = null, string? id = null,
        [CallerFilePath] string filePath = "", [CallerLineNumber] int lineNumber = 0)
    {
        ArgumentNullException.ThrowIfNull(gui);
        (min, max) = NumberFieldBehavior.Order(min, max);
        value = Math.Clamp(value, min, max);

        var node = FieldNode(gui, NumberClass, classes, id, enabled, gui.ControlStyle.FieldWidth,
            gui.ControlStyle.FieldHeight, filePath, lineNumber);
        var nodeId = node.Id;
        var field = gui.ControlState(nodeId, static () => new NumberFieldBehavior());

        var original = value;
        field.BeginFrame(gui);
        field.Sync(value, format, mixed);

        using (node.AlignContentY(0.5f).Enter())
        {
            var fontSize = FieldFontSize(gui);
            gui.ClipContent();
            var interactable = gui.GetInteractable();
            value = field.Update(gui, interactable, value, min, max, format, fontSize, enabled);

            DrawSelection(gui, field.Buffer, field.Buffer.Text, fontSize);
            DrawInputText(gui, field.Buffer.Text, mixed ? "—" : "", fontSize, enabled);
            DrawCursor(gui, field.Buffer, field.Buffer.Text, fontSize);
        }

        if (gui.Pass == Pass.Pass2Render)
        {
            if (!value.Equals(original))
            {
                node.Raise(NodeSignals.Changed);
            }

            if (field.Committed)
            {
                node.Raise(NodeSignals.Submitted);
            }
        }

        return node;
    }

    /// <summary>Float wrapper over the double field, for callers whose values are floats.</summary>
    [PublicAPI]
    public static ControlNode NumberField(this Gui gui, ref float value,
        float step = 1f, float min = float.MinValue, float max = float.MaxValue, string format = "0.##",
        float dragSensitivity = 1f, bool mixed = false, bool enabled = true,
        IReadOnlyList<string>? classes = null, string? id = null,
        [CallerFilePath] string filePath = "", [CallerLineNumber] int lineNumber = 0)
    {
        double d = value;
        var node = gui.NumberField(ref d, step, min, max, format, dragSensitivity, mixed, enabled, classes,
            id, filePath, lineNumber);
        value = (float)d;
        return node;
    }

}
