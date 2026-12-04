extern alias Vulkan;

using Silk.NET.Maths;
using Silk.NET.Windowing;

namespace Guinevere.Tests.Profiling;

/// <summary>Verifies the Vulkan render paths using a hidden native window.</summary>
[Collection("Native renderers")]
public sealed class VulkanRendererSmokeTests
{
    /// <summary>Reports whether the current test run opts into native rendering.</summary>
    public static bool NativeEnabled => Guinevere.Tests.Integrations.NativeOpenGlRendererTests.NativeEnabled;

    /// <summary>Draws one frame before resizing and another at the new size.</summary>
    [Theory(Skip = "Set MASS4_NATIVE_RENDER_TESTS=1 on Linux with an X11 display and Vulkan support.",
        SkipUnless = nameof(NativeEnabled))]
    [InlineData(true)]
    [InlineData(false)]
    public void HiddenWindowInitializesRendersResizesAndDisposes(bool forceRaster)
    {
        const string rendererVariable = "GUINEVERE_RENDERER";
        var previousRenderer = Environment.GetEnvironmentVariable(rendererVariable);
        Environment.SetEnvironmentVariable(rendererVariable, forceRaster ? "raster" : null);
        try
        {
            var options = WindowOptions.DefaultVulkan;
            options.Size = new Vector2D<int>(64, 64);
            options.IsVisible = false;
            options.VSync = false;
            using var window = Window.Create(options);
            window.Initialize();
            using var renderer = new Vulkan::Guinevere.CanvasRenderer();
            renderer.Initialize(64, 64, window);
            if (forceRaster)
            {
                Assert.False(renderer.IsGpuAccelerated);
            }

            var draws = 0;
            renderer.Render(canvas =>
            {
                canvas.DrawColor(SkiaSharp.SKColors.CornflowerBlue);
                draws++;
            });
            Assert.Equal(1, draws);
            renderer.Resize(96, 64);
            renderer.Render(canvas =>
            {
                canvas.DrawColor(SkiaSharp.SKColors.CornflowerBlue);
                draws++;
            });
            Assert.Equal(2, draws);
        }
        finally
        {
            Environment.SetEnvironmentVariable(rendererVariable, previousRenderer);
        }
    }
}
