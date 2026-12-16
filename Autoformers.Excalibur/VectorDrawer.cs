namespace Autoformers;

/// <summary>Vector2, Vector3 and Vector4 as one row of per-axis scrub fields.</summary>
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
        for (var i = 0; i < parts.Length; i++)
        {
            var axis = i;
            var part = field.Project<object, double>(field.Label, value => Split(value)[axis], (value, updated) =>
            {
                var own = Split(value);
                own[axis] = updated;
                return Compose(Array.ConvertAll(own, p => (float)p));
            });
            if (FormControls.AxisField(gui, i, parts[i], $"{id}/a{i}", out var next, part.HasMixedValue))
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
        var lowControl = gui.Slider(ref lower, (float)min, upper, id: $"{id}/minimum").Width(Size.Expand());
        var highControl = gui.Slider(ref upper, lower, (float)max, id: $"{id}/maximum").Width(Size.Expand());
        if (gui.Pass == Pass.Pass2Render && (lowControl.Changed || highControl.Changed))
        {
            WriteRange(field, lower, upper, lowControl.Changed, highControl.Changed, (float)min, (float)max);
        }
        if (slider.ShowFields)
        {
            var lowChanged = FormControls.NumberEditor(gui, lower, $"{id}/minimum-field", false, min, upper,
                out var lowEdit, field.HasMixedValue);
            var highChanged = FormControls.NumberEditor(gui, upper, $"{id}/maximum-field", false, lower, max,
                out var highEdit, field.HasMixedValue);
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
