namespace Autoformers;

/// <summary>
/// Vector2, Vector3 and Vector4 as one row of per-axis scrub fields, or a dual-thumb slider for a
/// <c>[MinMaxSlider]</c> Vector2. A <c>[Delayed]</c> vector writes an axis only when typed text is committed.
/// </summary>
sealed class VectorDrawer : IPropertyDrawer
{
    internal static readonly VectorDrawer Instance = new();

    public void Draw(Gui gui, FormField field, string id, FormRenderContext context) =>
        FormControls.Row(gui, field.Label, id, () => DrawValue(gui, field, id, context), context.Modified(field),
            inlineField: field, context: context,
            suffix: field.Attribute<SuffixLabelAttribute>()?.Text);

    public bool DrawValue(Gui gui, FormField field, string id, FormRenderContext context)
    {
        if (field.ValueType == typeof(Vector2) && field.Attribute<MinMaxSliderAttribute>() is { } slider
            && BuiltinDrawers.PresentedSliderBounds(context, gui.Pass, id, field, slider, out var min, out var max))
        {
            DrawRange(gui, field, id, slider, min, max);
            return true;
        }
        var parts = Split(field.GetValue());
        var delayed = field.Attribute<DelayedAttribute>() is not null;
        for (var i = 0; i < parts.Length; i++)
        {
            var axis = i;
            var part = field.Project<object, double>(field.Label, value => Split(value)[axis], (value, updated) =>
            {
                var own = Split(value);
                own[axis] = updated;
                return Compose(Array.ConvertAll(own, p => (float)p));
            });
            if (FormControls.AxisField(gui, i, parts[i], $"{id}/a{i}", out var next, part.HasMixedValue,
                    delayed))
            {
                part.SetValue(next);
            }
        }
        return true;
    }

    static void DrawRange(Gui gui, FormField field, string id, MinMaxSliderAttribute slider, double min, double max)
    {
        var value = field.GetValue() is Vector2 current ? current : default;
        var lower = Math.Clamp(value.X, (float)min, (float)max);
        var upper = Math.Clamp(value.Y, lower, (float)max);
        var (shownLow, shownHigh) = (lower, upper);
        gui.RangeSlider(ref lower, ref upper, (float)min, (float)max, id: $"{id}/range")
            .Width(Size.Expand()).Height(new FormStyle(gui).RowHeight);
        var lowChanged = !lower.Equals(shownLow);
        var highChanged = !upper.Equals(shownHigh);
        if (gui.Pass == Pass.Pass2Render && (lowChanged || highChanged))
        {
            WriteRange(field, lower, upper, lowChanged, highChanged, (float)min, (float)max);
        }
        if (slider.ShowFields)
        {
            var width = new FormStyle(gui).FontSize * 6f;
            lowChanged = FormControls.NumberEditor(gui, lower, $"{id}/minimum-field", false, min, upper,
                out var lowEdit, field.HasMixedValue, width: width);
            highChanged = FormControls.NumberEditor(gui, upper, $"{id}/maximum-field", false, lower, max,
                out var highEdit, field.HasMixedValue, width: width);
            if (gui.Pass == Pass.Pass2Render && (lowChanged || highChanged))
            {
                WriteRange(field, (float)lowEdit, (float)highEdit, lowChanged, highChanged, (float)min, (float)max);
            }
        }
    }

    static void WriteRange(FormField field, float lower, float upper, bool lowChanged, bool highChanged,
        float min, float max)
    {
        foreach (var source in field.Sources)
        {
            var current = source.GetValue() is Vector2 vector ? vector : default;
            var nextLow = Math.Clamp(lowChanged ? lower : current.X, min, max);
            var nextHigh = Math.Clamp(highChanged ? upper : current.Y, nextLow, max);
            source.SetValue(new Vector2(nextLow, nextHigh));
        }
    }

    static double[] Split(object? value) => value switch
    {
        Vector2 v => [v.X, v.Y],
        Vector3 v => [v.X, v.Y, v.Z],
        Vector4 v => [v.X, v.Y, v.Z, v.W],
        _ => [],
    };

    static object Compose(float[] f) => f.Length switch
    {
        2 => new Vector2(f[0], f[1]),
        3 => new Vector3(f[0], f[1], f[2]),
        _ => new Vector4(f[0], f[1], f[2], f[3]),
    };
}
