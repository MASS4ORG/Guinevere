namespace Guinevere;

/// <summary>
/// The two-dimensional surface of a color picker, such as a saturation/value square or a hue wheel. Implement it to
/// add a shape to <see cref="ControlsExtensions.ColorArea"/>; the area handles input, focus and the cursor ring.
/// </summary>
public interface IColorPickerShape
{
    /// <summary>Name shown wherever shapes are listed.</summary>
    string Name { get; }

    /// <summary>The channel this shape leaves out, which the default picker edits with a strip beside it.</summary>
    HsvChannel Companion { get; }

    /// <summary>Paints the surface for <paramref name="value"/>; called in the render pass only.</summary>
    /// <param name="gui">The GUI drawing into the area node; <see cref="ColorPaint"/> has helpers.</param>
    /// <param name="rect">The area's content rectangle.</param>
    /// <param name="value">The color being edited.</param>
    void Draw(Gui gui, Rect rect, Hsva value);

    /// <summary>Where <paramref name="value"/> sits on the surface, for the cursor ring and keyboard nudges.</summary>
    /// <param name="rect">The area's content rectangle.</param>
    /// <param name="value">The color being edited.</param>
    Vector2 Cursor(Rect rect, Hsva value);

    /// <summary>The color under <paramref name="point"/>, clamped onto the surface; the companion channel is kept.</summary>
    /// <param name="rect">The area's content rectangle.</param>
    /// <param name="point">Pointer position, possibly outside the surface while dragging.</param>
    /// <param name="value">The color before the pick.</param>
    Hsva Pick(Rect rect, Vector2 point, Hsva value);
}

/// <summary>The built-in <see cref="IColorPickerShape"/> implementations.</summary>
public static class ColorPickerShapes
{
    /// <summary>Saturation left to right and value bottom to top, for the current hue.</summary>
    public static IColorPickerShape Rectangle { get; } = new HsvRectangle();

    /// <summary>Hue around a disc and saturation from its center, for the current value.</summary>
    public static IColorPickerShape Wheel { get; } = new HueWheel();

    /// <summary>The shapes shipped with the picker.</summary>
    public static IReadOnlyList<IColorPickerShape> All { get; } = [Rectangle, Wheel];

    sealed class HsvRectangle : IColorPickerShape
    {
        public string Name => "Rectangle";
        public HsvChannel Companion => HsvChannel.Hue;

        public void Draw(Gui gui, Rect rect, Hsva value)
        {
            if (gui.Pass != Pass.Pass2Render)
            {
                return;
            }

            gui.DrawRect(rect, new Hsva(value.H, 1f, 1f).ToColor());
            ColorPaint.FillGradient(gui, rect, Color.White, new Color(Color.White, 0f));
            ColorPaint.FillGradient(gui, rect, Color.Black, new Color(Color.Black, 0f), vertical: true);
        }

        public Vector2 Cursor(Rect rect, Hsva value) => ColorPickerGeometry.SaturationValuePoint(rect, value);

        public Hsva Pick(Rect rect, Vector2 point, Hsva value) =>
            ColorPickerGeometry.PickSaturationValue(rect, point, value);
    }

    sealed class HueWheel : IColorPickerShape
    {
        public string Name => "Wheel";
        public HsvChannel Companion => HsvChannel.Value;

        public void Draw(Gui gui, Rect rect, Hsva value)
        {
            if (gui.Pass != Pass.Pass2Render)
            {
                return;
            }

            var (center, radius) = ColorPickerGeometry.WheelDisc(rect);
            ColorPaint.FillHueWheel(gui, center, radius);
            ColorPaint.FillRadial(gui, center, radius, Color.White, new Color(Color.White, 0f));
            gui.DrawCircle(center, radius, new Color(Color.Black, 1f - Math.Clamp(value.V, 0f, 1f)));
        }

        public Vector2 Cursor(Rect rect, Hsva value) => ColorPickerGeometry.WheelPoint(rect, value);

        public Hsva Pick(Rect rect, Vector2 point, Hsva value) => ColorPickerGeometry.PickWheel(rect, point, value);
    }
}
