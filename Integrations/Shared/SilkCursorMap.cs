using Silk.NET.Input;

namespace Guinevere;

static class SilkCursorMap
{
    static readonly Dictionary<PointerCursor, StandardCursor> Cursors = new()
    {
        [PointerCursor.Arrow] = StandardCursor.Arrow,
        [PointerCursor.Text] = StandardCursor.IBeam,
        [PointerCursor.Hand] = StandardCursor.Hand,
        [PointerCursor.Crosshair] = StandardCursor.Crosshair,
        [PointerCursor.ResizeHorizontal] = StandardCursor.HResize,
        [PointerCursor.ResizeVertical] = StandardCursor.VResize,
        [PointerCursor.ResizeDiagonalNorthWestSouthEast] = StandardCursor.NwseResize,
        [PointerCursor.ResizeDiagonalNorthEastSouthWest] = StandardCursor.NeswResize,
        [PointerCursor.NotAllowed] = StandardCursor.NotAllowed,
        [PointerCursor.Move] = StandardCursor.ResizeAll
    };

    internal static StandardCursor ToStandardCursor(PointerCursor cursor) =>
        Cursors.GetValueOrDefault(cursor, StandardCursor.Default);

    internal static CursorMode ToCursorMode(bool locked, bool visible) =>
        locked ? CursorMode.Disabled : UnlockedCursorMode(visible);

    static CursorMode UnlockedCursorMode(bool visible) => visible ? CursorMode.Normal : CursorMode.Hidden;
}
