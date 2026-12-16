namespace Autoformers;

/// <summary>The slider and number field a numeric <c>[Range]</c> member is drawn with.</summary>
static partial class BuiltinDrawers
{
    /// <summary>
    /// Draws a slider across the limits with a number field beside it. Both write through the field, which clamps to
    /// the live <c>[Range]</c> again, so a limit that moved since the frame was built cannot be exceeded.
    /// </summary>
    static void DrawRangeSlider(Gui gui, FormField field, Type type, string id, double current, double min,
        double max)
    {
        var style = new FormStyle(gui);
        var integral = FormControls.IsIntegral(type);
        var value = (float)Math.Clamp(current, min, max);
        var slider = gui.Slider(ref value, (float)min, (float)max, step: integral ? 1f : 0f, id: $"{id}/slider")
            .Width(Size.Expand()).Height(style.RowHeight);
        var typed = FormControls.NumberEditor(gui, value, $"{id}/num", integral, min, max, out var edited,
            field.HasMixedValue, width: style.FontSize * 6f);
        if (gui.Pass == Pass.Pass2Render && (slider.Changed || typed))
        {
            field.SetValue(FormControls.ToNumber(typed ? edited : value, type));
        }
    }
}
