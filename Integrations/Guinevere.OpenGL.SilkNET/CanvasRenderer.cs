using Silk.NET.OpenGL;
using SkiaSharp;

namespace Guinevere;

/// <summary>
/// Renders Guinevere frames into the window's OpenGL default framebuffer. Skia draws on the GPU through a GL context;
/// when one cannot be created, or <c>GUINEVERE_RENDERER=raster</c> is set, Skia rasterizes on the CPU and the result is
/// uploaded as a texture and drawn as a full-screen quad.
/// </summary>
public class CanvasRenderer : ICanvasRenderer
{
    SKSurface? _surface;
    SKCanvas? _canvas;
    GL _gl = null!;
    SkiaGlTarget? _gpu;
    uint _texture;
    uint _shaderProgram;
    uint _vao, _vbo;
    int _width;
    int _height;

    /// <summary>Whether Skia draws on the GPU; false when it rasterizes on the CPU and the result is uploaded.</summary>
    public bool IsGpuAccelerated => _gpu is not null;

    /// <summary>
    /// Configures and initializes the renderer with a specified width, height, and OpenGL (GL) context.
    /// </summary>
    /// <param name="width">The width of the rendering surface in pixels.</param>
    /// <param name="height">The height of the rendering surface in pixels.</param>
    /// <param name="gl">The OpenGL context used for rendering operations.</param>
    public void Initialize(int width, int height, GL gl)
    {
        _gl = gl;
        _gpu = SkiaGlTarget.TryCreate(name => _gl.Context.GetProcAddress(name));

        Initialize(width, height);

        if (IsGpuAccelerated)
        {
            return;
        }
        // Enable blending for transparency
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
    }

    unsafe void SetupTexture()
    {
        // Create an empty texture of the right size
        _texture = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, _texture);

        // Initialize with empty data. The Skia surface is RGBA8888 and uploads are RGBA, so the
        // placeholder allocation matches.
        _gl.TexImage2D(TextureTarget.Texture2D,
            0, InternalFormat.Rgba,
            (uint)_width, (uint)_height, 0,
            PixelFormat.Rgba, PixelType.UnsignedByte,
            null);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
    }

    void SetupShaders()
    {
        // Load Shaders and compile the program
        var vertexShaderSource = GuiWindow.GetStringResource("Guinevere.shader.vert");
        var fragmentShaderSource = GuiWindow.GetStringResource("Guinevere.shader.frag");

        // Create the vertex shader
        var vertexShader = _gl.CreateShader(ShaderType.VertexShader);
        _gl.ShaderSource(vertexShader, vertexShaderSource);
        _gl.CompileShader(vertexShader);

        // Check compilation
        _gl.GetShader(vertexShader, ShaderParameterName.CompileStatus, out var vStatus);
        if (vStatus != (int)GLEnum.True)
        {
            throw new Exception("Vertex shader failed to compile: " + _gl.GetShaderInfoLog(vertexShader));
        }

        // Create the fragment shader
        var fragmentShader = _gl.CreateShader(ShaderType.FragmentShader);
        _gl.ShaderSource(fragmentShader, fragmentShaderSource);
        _gl.CompileShader(fragmentShader);

        // Check compilation
        _gl.GetShader(fragmentShader, ShaderParameterName.CompileStatus, out var fStatus);
        if (fStatus != (int)GLEnum.True)
        {
            throw new Exception("Fragment shader failed to compile: " + _gl.GetShaderInfoLog(fragmentShader));
        }

        // Create and link the program
        _shaderProgram = _gl.CreateProgram();
        _gl.AttachShader(_shaderProgram, vertexShader);
        _gl.AttachShader(_shaderProgram, fragmentShader);
        _gl.LinkProgram(_shaderProgram);
    }

    void SetupQuad()
    {
        // Full screen quad vertices (position + texture coordinates)
        float[] vertices =
        [
            // positions     // texture coords
            1.0f, 1.0f, 1.0f, 1.0f, // top right
            1.0f, -1.0f, 1.0f, 0.0f, // bottom right
            -1.0f, -1.0f, 0.0f, 0.0f, // bottom left
            -1.0f, 1.0f, 0.0f, 1.0f // top left
        ];

        uint[] indices =
        [
            0, 1, 3, // first triangle
            1, 2, 3 // second triangle
        ];
        _vao = _gl.GenVertexArray();
        _vbo = _gl.GenBuffer();
        var ebo = _gl.GenBuffer();

        SetupQuadBuffers(vertices, indices, ebo);
        SetupQuadAttributes();
    }

    void SetupQuadBuffers(float[] vertices, uint[] indices, uint ebo)
    {
        _gl.BindVertexArray(_vao);
        UploadBuffer<float>(BufferTargetARB.ArrayBuffer, _vbo, vertices);
        UploadBuffer<uint>(BufferTargetARB.ElementArrayBuffer, ebo, indices);
    }

    unsafe void UploadBuffer<T>(BufferTargetARB target, uint bufferId, ReadOnlySpan<T> values) where T : unmanaged
    {
        _gl.BindBuffer(target, bufferId);
        fixed (T* buffer = values)
        {
            _gl.BufferData(target, (nuint)(values.Length * sizeof(T)), buffer, BufferUsageARB.StaticDraw);
        }
    }

    void SetupQuadAttributes()
    {
        _gl.EnableVertexAttribArray(0);
        _gl.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 0);
        _gl.EnableVertexAttribArray(1);
        _gl.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 2 * sizeof(float));
        _gl.BindVertexArray(0);
    }

    /// <inheritdoc/>
    public void Render(Action<SKCanvas> draw)
    {
        if (_gpu is not null)
        {
            _gpu.Render(draw, SKColors.Black);
            return;
        }

        RenderRaster(draw);
    }

    void RenderRaster(Action<SKCanvas> draw)
    {
        if (_canvas is not { } canvas)
        {
            return;
        }

        // Clear canvas and draw using Skia
        canvas.Clear(SKColors.Black);
        draw(canvas);
        if (_canvas is { } current)
        {
            current.Flush();
            UploadRaster();
        }
    }

    unsafe void UploadRaster()
    {
        // The surface is read in place; it is not drawn again until the upload below has consumed it.
        using var pixels = _surface?.PeekPixels();
        if (pixels == null)
        {
            return;
        }

        _gl.BindTexture(TextureTarget.Texture2D, _texture);

        var pixelFormat = PixelFormat.Rgba;

        _gl.TexSubImage2D(TextureTarget.Texture2D,
            0, 0, 0,
            (uint)pixels.Width, (uint)pixels.Height,
            pixelFormat, PixelType.UnsignedByte,
            (void*)pixels.GetPixels());

        _gl.Clear(ClearBufferMask.ColorBufferBit);

        // Draw the quad with the texture
        _gl.UseProgram(_shaderProgram);
        _gl.BindVertexArray(_vao);
        _gl.BindTexture(TextureTarget.Texture2D, _texture);
        _gl.DrawElements(PrimitiveType.Triangles,
            6, DrawElementsType.UnsignedInt, null);
    }

    /// <inheritdoc/>
    public void Resize(int width, int height)
    {
        if (!CanResize(width, height))
        {
            return;
        }

        _width = width;
        _height = height;

        if (_gpu is not null)
        {
            _gpu.Resize(width, height);
            return;
        }

        ResizeRaster(width, height);
    }

    bool CanResize(int width, int height) => Math.Min(width, height) > 0 && !(_width, _height).Equals((width, height));

    void ResizeRaster(int width, int height)
    {
        _surface?.Dispose();
        _surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888));
        _canvas = _surface?.Canvas;

        // Recreate texture with a new size
        _gl.DeleteTexture(_texture);
        SetupTexture();
    }

    /// <inheritdoc/>
    public void Initialize(int width, int height)
    {
        _width = width;
        _height = height;

        if (_gpu is not null)
        {
            _gpu.Resize(width, height);
            return;
        }

        _surface = SKSurface.Create(
            new SKImageInfo(width, height, SKColorType.Rgba8888));
        _canvas = _surface?.Canvas;

        // Set up OpenGL resources
        SetupTexture();
        SetupShaders();
        SetupQuad();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _canvas = null;
        _surface?.Dispose();
        if (_gpu is not null)
        {
            _gpu.Dispose();
            _gpu = null;
            return;
        }

        // Clean up OpenGL resources
        _gl.DeleteTexture(_texture);
        _gl.DeleteVertexArray(_vao);
        _gl.DeleteBuffer(_vbo);
        _gl.DeleteProgram(_shaderProgram);
    }
}
