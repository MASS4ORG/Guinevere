extern alias OpenTk;

using OpenTK.Windowing.Desktop;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using GLFWBindingsContext = OpenTK.Windowing.GraphicsLibraryFramework.GLFWBindingsContext;
using OpenTkRenderer = OpenTk::Guinevere.CanvasRenderer;

namespace Guinevere.Tests.Integrations;

/// <summary>Serializes tests that set renderer environment variables and create native contexts.</summary>
[CollectionDefinition("Native renderers", DisableParallelization = true)]
public sealed class NativeRenderersCollection { }

/// <summary>Verifies the OpenTK and Silk OpenGL render paths using hidden native windows.</summary>
[Collection("Native renderers")]
public sealed class NativeOpenGlRendererTests
{
    /// <summary>Reports whether the current test run opts into native rendering.</summary>
    public static bool NativeEnabled => OperatingSystem.IsLinux()
        && Environment.GetEnvironmentVariable("MASS4_NATIVE_RENDER_TESTS") == "1"
        && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"));

    /// <summary>Draws before and after a resize with each renderer mode.</summary>
    [Fact(Skip = "Set MASS4_NATIVE_RENDER_TESTS=1 with a reachable Linux display.", SkipUnless = nameof(NativeEnabled))]
    public void OpenTkRendererInitializesRendersResizesAndDisposesOnGpuAndRasterPaths()
    {
        var checkThread = GLFWProvider.CheckForMainThread;
        GLFWProvider.CheckForMainThread = false;
        try
        {
            using var window = new NativeWindow(new NativeWindowSettings
            {
                ClientSize = new OpenTK.Mathematics.Vector2i(48, 32),
                StartVisible = false
            });
            window.Context.MakeCurrent();
            OpenTK.Graphics.OpenGL4.GL.LoadBindings(new GLFWBindingsContext());

            ExerciseBothPaths(static () => new OpenTkRenderer(),
                static (renderer, width, height) => ((OpenTkRenderer)renderer).Initialize(width, height));
        }
        finally
        {
            GLFWProvider.CheckForMainThread = checkThread;
        }
    }

    /// <summary>Draws before and after a resize with Silk OpenGL in each renderer mode.</summary>
    [Fact(Skip = "Set MASS4_NATIVE_RENDER_TESTS=1 with a reachable Linux display.", SkipUnless = nameof(NativeEnabled))]
    public void SilkOpenGlRendererInitializesRendersResizesAndDisposesOnGpuAndRasterPaths()
    {
        var options = WindowOptions.Default;
        options.Size = new Vector2D<int>(48, 32);
        options.IsVisible = false;
        using var window = Window.Create(options);
        window.Initialize();
        using var gl = window.CreateOpenGL();

        var context = gl;
        ExerciseBothPaths(static () => new CanvasRenderer(),
            (renderer, width, height) => ((CanvasRenderer)renderer).Initialize(width, height, context));
    }

    /// <summary>Checks that locking a pointer takes precedence over visibility.</summary>
    [Theory]
    [InlineData(false, false, CursorMode.Hidden)]
    [InlineData(false, true, CursorMode.Normal)]
    [InlineData(true, false, CursorMode.Disabled)]
    [InlineData(true, true, CursorMode.Disabled)]
    public void SilkCursorModeMapsLockAndVisibility(bool locked, bool visible, CursorMode expected)
    {
        Assert.Equal(expected, SilkCursorMap.ToCursorMode(locked, visible));
    }

    static void ExerciseBothPaths(
        Func<ICanvasRenderer> create,
        Action<ICanvasRenderer, int, int> initialize)
    {
        var previous = Environment.GetEnvironmentVariable("GUINEVERE_RENDERER");
        try
        {
            foreach (var rendererMode in new[] { "raster", "gpu" })
            {
                Environment.SetEnvironmentVariable("GUINEVERE_RENDERER", rendererMode);
                using var renderer = create();
                initialize(renderer, 48, 32);
                var draws = 0;
                renderer.Render(canvas =>
                {
                    canvas.DrawColor(SKColors.CornflowerBlue);
                    draws++;
                });
                renderer.Resize(64, 40);
                renderer.Render(_ => draws++);
                Assert.Equal(2, draws);
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("GUINEVERE_RENDERER", previous);
        }
    }
}
