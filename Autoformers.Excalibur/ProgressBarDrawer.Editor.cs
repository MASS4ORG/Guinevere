namespace Autoformers;

/// <summary>Draws a <c>[ProgressBar]</c> as its field's editor: click or drag to set the value.</summary>
sealed partial class ProgressBarDrawer
{
    /// <summary>What one frame draws, resolved once so both GUI passes agree.</summary>
    sealed record View(bool Usable, double Min, double Max, double? Value, Color Fill, Color Track, string? Label);

    /// <summary>
    /// Draws the bar in place of the numeric editor. A writable field follows the pointer while it is pressed on the
    /// bar and writes each changed value through the field; a read-only field only shows its value.
    /// </summary>
    internal static void DrawEditor(Gui gui, FormField field, Type type, string id, FormRenderContext context,
        ProgressBarAttribute bar, bool readOnly)
    {
        var view = context.Presented($"{id}/progress/view", gui.Pass, () => Resolve(gui, field, bar, type));
        if (!view.Usable)
        {
            BuiltinDrawers.Summary.DrawValue(gui, field, id, context);
            return;
        }

        var style = new FormStyle(gui);
        var integral = FormControls.IsIntegral(type);
        using (gui.Node(-1, Math.Max(style.RowHeight, bar.Height), $"{id}/progress").Width(Size.Expand())
                   .AlignContentY(0.5f).Enter())
        {
            using (gui.Node(-1, bar.Height, $"{id}/progress/bar").ExpandWidth().AlignContentY(0.5f)
                       .AlignContentX(bar.ValueLabelAlignment switch
                       {
                           ProgressBarAlignment.Left => 0f,
                           ProgressBarAlignment.Right => 1f,
                           _ => 0.5f,
                       }).Enter())
            {
                var shown = view.Value;
                if (gui.Pass == Pass.Pass2Render)
                {
                    var rect = gui.CurrentNode.Rect;
                    shown = readOnly ? shown : Edit(gui, field, type, id, context, view, rect, integral) ?? shown;
                    Paint(gui, rect, view, shown, bar.Segmented && integral);
                }

                if (bar.DrawValueLabel)
                {
                    DrawLabel(gui, style, bar, view, shown, integral);
                }
            }
        }
    }

    /// <summary>The value under the pointer while it is held on the bar, written to the field; null when untouched.</summary>
    static double? Edit(Gui gui, FormField field, Type type, string id, FormRenderContext context, View view,
        Rect rect, bool integral)
    {
        var key = $"{id}/progress/drag";
        if (gui.GetInteractable().OnClick())
        {
            context.SetDragging(key, true);
        }

        if (!gui.Input.IsMouseButtonDown(MouseButton.Left))
        {
            context.SetDragging(key, false);
        }

        if (!context.IsDragging(key) || rect.W <= 0)
        {
            return null;
        }

        var fraction = Math.Clamp((gui.LocalMousePosition.X - rect.X) / rect.W, 0f, 1f);
        var next = view.Min + fraction * (view.Max - view.Min);
        next = integral ? Math.Round(next, MidpointRounding.AwayFromZero) : next;
        if (view.Value is { } current && Math.Abs(next - current) <= 1e-9 * Math.Max(1d, Math.Abs(current)))
        {
            return null;
        }

        field.SetValue(FormControls.ToNumber(next, type));
        return next;
    }

    static void Paint(Gui gui, Rect rect, View view, double? shown, bool segmented)
    {
        var radius = Math.Min(3f, rect.H / 2f);
        var count = (int)Math.Round(view.Max - view.Min);
        var fraction = shown is { } value ? Math.Clamp((value - view.Min) / (view.Max - view.Min), 0d, 1d) : 0d;
        if (!segmented || count is < 2 or > 512 || rect.W / count < 3f)
        {
            gui.DrawRect(rect, view.Track, radius);
            var width = (float)(rect.W * fraction);
            if (width > 0f)
            {
                gui.DrawRect(new Rect(rect.X, rect.Y, width, rect.H), view.Fill, Math.Min(radius, width / 2f));
            }

            return;
        }

        var filled = (int)Math.Round(fraction * count);
        var step = rect.W / count;
        for (var index = 0; index < count; index++)
        {
            gui.DrawRect(new Rect(rect.X + index * step, rect.Y, step - 1f, rect.H),
                index < filled ? view.Fill : view.Track);
        }
    }

    static void DrawLabel(Gui gui, FormStyle style, ProgressBarAttribute bar, View view, double? shown, bool integral)
    {
        var text = view.Label ?? (shown is { } value
            ? value.ToString(integral ? "0" : "0.##", CultureInfo.InvariantCulture)
            : "—");
        var outline = new TextEffects { Outline = new TextEffects.TextOutline(Color.FromArgb(150, 0, 0, 0), 0.6f) };
        gui.DrawText(text, Math.Clamp(bar.Height - 2f, 6f, style.FontSize), Color.White, centerInRect: false,
            effects: outline);
    }

    /// <summary>Reads bounds, value, colors and label text once; a getter that fails is reported and ignored.</summary>
    static View Resolve(Gui gui, FormField field, ProgressBarAttribute bar, Type type)
    {
        var style = new FormStyle(gui);
        var fallback = new View(false, 0, 1, null, Color.Transparent, Color.Transparent, null);
        if (!TryBounds(field, bar, out var min, out var max))
        {
            return fallback;
        }

        double? value = null;
        if (!field.HasMixedValue && field.GetValue() is { } raw)
        {
            value = Finite(field, raw);
        }

        var sample = value ?? min;
        var fill = ResolveColor(field, bar.ColorGetter, sample)
            ?? Color.FromArgb(255, Channel(bar.R), Channel(bar.G), Channel(bar.B));
        var track = ResolveColor(field, bar.BackgroundColorGetter, sample) ?? style.Border;
        return new View(true, min, max, value, fill, track, CustomLabel(field, bar, value, type));
    }

    static double? Finite(FormField field, object raw)
    {
        try
        {
            var number = Convert.ToDouble(raw, CultureInfo.InvariantCulture);
            if (double.IsFinite(number))
            {
                return number;
            }

            Report(field, new ArgumentOutOfRangeException(nameof(raw), "Progress bar values must be finite."));
        }
        catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException)
        {
            Report(field, ex);
        }

        return null;
    }

    static string? CustomLabel(FormField field, ProgressBarAttribute bar, double? value, Type type)
    {
        if (!bar.DrawValueLabel || bar.CustomValueStringGetter is not { } getter || value is not { } current
            || !PresentationMember.TryReadWith(field, getter, FormControls.ToNumber(current, type), out var text))
        {
            return null;
        }

        return Convert.ToString(text, CultureInfo.InvariantCulture);
    }

    static Color? ResolveColor(FormField field, string? getter, double sample)
    {
        if (getter is null || !PresentationMember.TryReadWith(field, getter, sample, out var resolved))
        {
            return null;
        }

        switch (resolved)
        {
            case Color color:
                return color;
            case System.Drawing.Color color:
                return Color.FromArgb(color.A, color.R, color.G, color.B);
            default:
                Report(field, new InvalidOperationException($"Color member '{getter}' must return a color."));
                return null;
        }
    }

    static int Channel(float value) => (int)MathF.Round(Math.Clamp(value, 0f, 1f) * 255f);
}
