using System.Reflection;
using Guinevere;
using SkiaSharp;

namespace Example04;

/// <summary>Runs the Excalibur charts gallery through the desktop host or the software smoke path.</summary>
/// <summary>Entry point for the Example 04 Charts example.</summary>
public static class Program
{
    /// <summary>Opens the gallery, or renders each chart using a software surface with <c>--headless</c>.</summary>
    /// <summary>Starts the example application.</summary>
    /// <param name="args">Command-line arguments supplied to the application.</param>
    public static void Main(string[] args)
    {
        const int width = 1120;
        const int height = 760;
        var gui = new Gui();
        ExcaliburStyles.Ensure(gui);
        using var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("Example04.Styles.charts.pss")!;
        using var reader = new StreamReader(resource);
        gui.StyleSheets.Add(StyleSheet.Parse(reader.ReadToEnd()));
        var gallery = new ChartsGallery(gui);
        if (args.Contains("--headless", StringComparer.Ordinal))
        {
            gui.Input = new ScriptedInputHandler();
            gui.ConfigureFonts(Font.FromFamilyName("sans-serif", 14));
            using var surface = SKSurface.Create(new SKImageInfo(width, height));
            for (var view = 0; view < ChartsGallery.ViewCount; view++)
            {
                gallery.SelectView(view);
                Render($"view {view}");
            }
            gallery.CheckVariants(Render);
            return;

            void Render(string scenario)
            {
                gui.UpdateFrameTime(1d / 60);
                // ReSharper disable once AccessToDisposedClosure - Render runs synchronously inside this using scope
                gui.RenderFrame(surface.Canvas, gallery.Draw);
                if (gallery.PlotCommands == 0)
                {
                    throw new InvalidOperationException($"Chart {scenario} produced no draw commands.");
                }
            }
        }
        using var window = new GuiWindow(gui, width: width, height: height, title: "Guinevere Charts");
        window.RunGui(gallery.Draw);
    }
}
