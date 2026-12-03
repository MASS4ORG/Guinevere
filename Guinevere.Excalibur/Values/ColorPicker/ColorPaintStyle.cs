using System.Runtime.CompilerServices;

[assembly: TypeForwardedTo(typeof(Guinevere.ColorChannel))]
[assembly: TypeForwardedTo(typeof(Guinevere.IColorPickerMode))]
[assembly: TypeForwardedTo(typeof(Guinevere.ColorPickerModes))]
[assembly: TypeForwardedTo(typeof(Guinevere.ColorPaint))]
[assembly: TypeForwardedTo(typeof(Guinevere.HsvChannel))]

namespace Guinevere;

/// <summary>Paints picker parts with the colors of the current node's styled parts.</summary>
public static class ColorPaintStyle
{
    extension(ColorPaint)
    {
        /// <summary>
        /// Fills <paramref name="rect"/> with the checkerboard drawn under translucent colors, in the current node's
        /// <c>checker</c> part colors (<c>background-color</c> and <c>color</c>).
        /// </summary>
        /// <param name="gui">The GUI drawing into the current node.</param>
        /// <param name="rect">The area to fill.</param>
        /// <param name="cell">Side of one square.</param>
        public static void FillChecker(Gui gui, Rect rect, float cell = 6f)
        {
            if (gui.Pass != Pass.Pass2Render)
            {
                return;
            }

            var style = gui.ResolvePart("checker");
            ColorPaint.FillChecker(gui, rect, style.GetColor("background-color") ?? Color.White,
                style.GetColor("color") ?? Color.LightGray, cell);
        }
    }
}
