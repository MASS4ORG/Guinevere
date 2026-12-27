using System.Runtime.CompilerServices;

namespace Guinevere.Tests.Mocks;

/// <summary>Creates raster canvases that keep their native surface alive for as long as the canvas is referenced.</summary>
static class OffscreenCanvas
{
    static readonly ConditionalWeakTable<SKCanvas, SKSurface> Owners = [];

    /// <summary>Creates a canvas; without the retained surface a collection would free the memory it draws to.</summary>
    internal static SKCanvas Create(int width, int height)
    {
        var surface = SKSurface.Create(new SKImageInfo(width, height));
        Owners.Add(surface.Canvas, surface);
        return surface.Canvas;
    }
}
