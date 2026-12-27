using Guinevere;
using SkiaSharp;

namespace Example05;

/// <summary>Toolbar icons drawn as geometry and tinted by the button's text color.</summary>
static class DemoIcons
{
    internal static readonly Icon ToStart = Make("M4 5V19 M12 6L6 12L12 18Z M20 6L14 12L20 18Z");
    internal static readonly Icon PreviousFrame = Make("M15 5L6 12L15 19Z M19 5V19");
    internal static readonly Icon Play = Make("M7 4L20 12L7 20Z");
    internal static readonly Icon Pause = Make("M8 4V20 M16 4V20");
    internal static readonly Icon NextFrame = Make("M9 5L18 12L9 19Z M5 5V19");
    internal static readonly Icon ToEnd = Make("M20 5V19 M4 6L10 12L4 18Z M12 6L18 12L12 18Z");
    internal static readonly Icon Loop = Make("M17 3L21 7L17 11 M3 12C3 9 5 7 8 7H21 M7 21L3 17L7 13 "
        + "M21 12C21 15 19 17 16 17H3");
    internal static readonly Icon Undo = Make("M9 4L4 9L9 14 M4 9H13C21 9 21 20 13 20");
    internal static readonly Icon Redo = Make("M15 4L20 9L15 14 M20 9H11C3 9 3 20 11 20");
    internal static readonly Icon Split = Make("M6 3A3 3 0 1 0 6 9A3 3 0 1 0 6 3 M6 15A3 3 0 1 0 6 21"
        + "A3 3 0 1 0 6 15 M8.5 7.5L20 18 M8.5 16.5L20 6");
    internal static readonly Icon Duplicate = Make("M9 9H21V21H9Z M15 9V3H3V15H9");
    internal static readonly Icon Delete = Make("M4 7H20 M9 7V3H15V7 M6 7L7 21H17L18 7 M10 11V17 M14 11V17");
    internal static readonly Icon AddMarker = Make("M9 4L15 11L9 18L3 11Z M18 13V21 M14 17H22");
    internal static readonly Icon Group = Make("M7 3H3V21H7 M17 3H21V21H17 M7 9H11V15H7Z M13 9H17V15H13Z");
    internal static readonly Icon Ungroup = Make("M3 4H11V12H3Z M13 12H21V20H13Z M19 4L15 8 M9 16L5 20");
    internal static readonly Icon Move = Make("M12 3V21 M3 12H21 M9 6L12 3L15 6 M9 18L12 21L15 18 "
        + "M6 9L3 12L6 15 M18 9L21 12L18 15");
    internal static readonly Icon Slip = Make("M3 4V20 M21 4V20 M7 12H17 M10 9L7 12L10 15 M14 9L17 12L14 15");
    internal static readonly Icon Grid = Make("M9 3V21 M15 3V21 M3 9H21 M3 15H21");
    internal static readonly Icon Stripes = Make("M3 4H21V9H3Z M3 15H21V20H3Z M5 6.5H19 M5 17.5H19");
    internal static readonly Icon Borders = Make("M3 6H21V18H3Z M7 10H17V14H7Z");
    internal static readonly Icon FitProject = Make("M9 3H3V9 M15 3H21V9 M3 15V21H9 M15 21H21V15");
    internal static readonly Icon FitSelection = Make("M9 3H3V9 M15 3H21V9 M3 15V21H9 M15 21H21V15 M9 9H15V15H9Z");

    static Icon Make(string data)
    {
        using var recorder = new SKPictureRecorder();
        var canvas = recorder.BeginRecording(new SKRect(0, 0, 24, 24));
        using var path = SKPath.ParseSvgPathData(data);
        using var paint = new SKPaint();
        paint.Color = SKColors.White;
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 2;
        paint.StrokeCap = SKStrokeCap.Round;
        paint.StrokeJoin = SKStrokeJoin.Round;
        paint.IsAntialias = true;
        canvas.DrawPath(path, paint);
        return Icon.FromPicture(recorder.EndRecording(), tintable: true);
    }
}
