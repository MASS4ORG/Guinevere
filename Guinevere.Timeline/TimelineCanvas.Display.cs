using System.Globalization;
using JetBrains.Annotations;
using MASS4.Timeline;

namespace Guinevere.Timeline;

/// <summary>Controls how the ruler displays timeline positions.</summary>
[PublicAPI]
public enum TimelineTimeFormat
{
    /// <summary>Displays seconds.</summary>
    Seconds,
    /// <summary>Displays frame indices.</summary>
    Frames,
    /// <summary>Displays sample indices.</summary>
    Samples,
    /// <summary>Displays non-drop SMPTE timecode.</summary>
    Timecode,
    /// <summary>Displays SMPTE drop-frame timecode for 30000/1001 or 60000/1001 frames per second.</summary>
    DropFrameTimecode
}

/// <summary>Provides timeline canvas display behavior.</summary>
public sealed partial class TimelineCanvas
{
    /// <summary>Gets or sets the ruler label format.</summary>
    public TimelineTimeFormat TimeFormat { get; set; }
    /// <summary>Gets or sets the sample rate for sample labels.</summary>
    public double SampleRate { get; set; } = 48000;

    /// <summary>Fits clips, markers, regions, and any additional content in the current viewport width.</summary>
    public void Fit(TimelineDocument document, TimelineRange? additionalRange = null)
    {
        if (ContentRange(document, additionalRange) is { } range)
        {
            var start = range.Start.TotalSeconds;
            var end = range.End.TotalSeconds;
            if (range.Duration == TimelineTime.Zero) { end += 1; }
            Viewport.Fit(start, end, _size.X - HeaderWidth);
        }
    }

    static TimelineRange? ContentRange(TimelineDocument document, TimelineRange? additionalRange = null)
    {
        var start = additionalRange?.Start;
        var end = additionalRange?.End;
        foreach (var clip in AllClips(document.Tracks)) { Include(clip.Start, clip.Range.End); }
        foreach (var marker in document.Markers) { Include(marker.Time, marker.Time); }
        foreach (var region in document.Regions) { Include(region.Range.Start, region.Range.End); }
        return start is { } first && end is { } last ? new TimelineRange(first, last - first) : null;

        void Include(TimelineTime from, TimelineTime to)
        {
            if (start is null || from < start.Value) { start = from; }
            if (end is null || to > end.Value) { end = to; }
        }
    }

    /// <summary>Fits the selected clips, or all clips when selection is empty, in the viewport.</summary>
    [PublicAPI]
    public void FitSelection(TimelineDocument document)
    {
        var clips = AllClips(document.Tracks).Where(clip => Selection.Count == 0 || Selection.Contains(clip.Id))
            .ToArray();
        if (clips.Length > 0)
        {
            Viewport.Fit(clips.Min(static clip => clip.Start.TotalSeconds),
                clips.Max(static clip => clip.Range.End.TotalSeconds), _size.X - HeaderWidth);
        }
    }

    double RulerStep()
    {
        var seconds = RulerLabelWidth() / _frameScale;
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(seconds)));
        return magnitude * (seconds / magnitude <= 1 ? 1 : seconds / magnitude <= 2 ? 2 :
            seconds / magnitude <= 5 ? 5 : 10);
    }

    double RulerLabelWidth()
    {
        if (TimeFormat is not (TimelineTimeFormat.Timecode or TimelineTimeFormat.DropFrameTimecode))
        {
            return 80;
        }

        var end = _frameStart + Math.Max(0, _frameWidth - HeaderWidth) / _frameScale;
        var digits = Math.Max(FormatTime(_frameStart).Length, FormatTime(end).Length);
        return Math.Max(120, digits * 8 + 10);
    }

    string FormatTime(double time) => TimeFormat switch
    {
        TimelineTimeFormat.Frames when FrameRate.Denominator > 0 =>
            Math.Round(time * FrameRate.Numerator / FrameRate.Denominator).ToString(CultureInfo.InvariantCulture) + "f",
        TimelineTimeFormat.Samples => Math.Round(time * SampleRate).ToString(CultureInfo.InvariantCulture) + "smp",
        TimelineTimeFormat.Timecode => TimelineTimecode.Format(TimelineTime.FromSeconds(time), FrameRate),
        TimelineTimeFormat.DropFrameTimecode => TimelineTimecode.Format(
            TimelineTime.FromSeconds(time), FrameRate, true),
        TimelineTimeFormat.Seconds => time.ToString("0.###", CultureInfo.InvariantCulture) + "s",
        _ => time.ToString("0.###", CultureInfo.InvariantCulture) + "s"
    };

    void DrawRulerLabels(Gui gui)
    {
        var step = RulerStep();
        var first = Math.Ceiling(_frameStart / step) * step;
        var count = (int)Math.Clamp(Math.Ceiling(Math.Max(0, _frameWidth - HeaderWidth) / (step * _frameScale)) + 1,
            0, 10000);
        for (var i = 0; i < count; i++)
        {
            var time = first + i * step;
            var x = HeaderWidth + (time - _frameStart) * _frameScale;
            if (x > _frameWidth)
            {
                break;
            }

            using var label = gui.Node((float)RulerLabelWidth(), RulerHeight).Absolute((float)x, 0)
                .HitTestVisible(false).Enter();
            gui.DrawText(FormatTime(time)).HitTestVisible(false);
        }
    }

    void PublishAccessibility(Gui gui, LayoutNode canvas)
    {
        if (!gui.Platform.TryGet<IAccessibilityTreeSink>(out var sink) || sink is null)
        {
            return;
        }

        sink.PublishElement(new AccessibilityElement(canvas.Id, null, ControlRole.Canvas, "Timeline",
            "Playhead " + FormatTime(Playhead), canvas.LocalToScreen(canvas.Rect), ControlVisualState.None));
        foreach (var (clip, row) in _clips)
        {
            var left = Math.Max(HeaderWidth, HeaderWidth + (clip.Start.TotalSeconds - _frameStart) * _frameScale);
            var right = Math.Min(_size.X, HeaderWidth + (clip.Range.End.TotalSeconds - _frameStart) * _frameScale);
            var rowTop = RulerHeight + row * TrackHeight - _frameOffset + 1;
            var top = Math.Max(RulerHeight, rowTop);
            var bottom = Math.Min(RulerHeight + BodyHeight, rowTop + TrackHeight - 2);
            if (bottom <= top) { continue; }
            var bounds = new Rect(canvas.Rect.X + (float)left, canvas.Rect.Y + (float)top,
                (float)Math.Max(1, right - left), (float)(bottom - top));
            sink.PublishElement(new AccessibilityElement(canvas.Id + "/" + clip.Id, canvas.Id, ControlRole.ListItem,
                clip.Name, FormatTime(clip.Start.TotalSeconds), canvas.LocalToScreen(bounds),
                Selection.Contains(clip.Id) ? ControlVisualState.Selected : ControlVisualState.None));
        }
    }

    void AnnounceTime(Gui gui, LayoutNode canvas)
    {
        if (gui.Platform.TryGet<IAccessibilityTreeSink>(out var sink) && sink is not null)
        {
            sink.Announce(canvas.Id, "Playhead " + FormatTime(Playhead));
        }
    }
}
