using Guinevere;
using MASS4.Timeline;

namespace Example05;

/// <summary>Provides the commands behind the toolbar, committed before the next build pass.</summary>
public static partial class Program
{
    static readonly List<Action> Pending = [];
    static readonly TimelineFrameRate?[] TimeModes = [new(24), new(30), new(60), new(30000, 1001), null];
    static int _frameRateIndex = 1;

    static void Queue(Gui gui, Action action)
    {
        Pending.Add(action);
        gui.RequestFrame();
    }

    static void Apply(Action action)
    {
        try { action(); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or OverflowException)
        {
            Notify(error.Message);
        }
    }

    /// <summary>Selects a time mode and moves all content onto its frames as a single undo step.</summary>
    internal static void SetTimeMode(int mode)
    {
        var previous = _frameRateIndex;
        if (mode == previous)
        {
            return;
        }

        UndoStack.Group(() =>
        {
            ApplyTimeMode(mode);
            UndoStack.Record(() => ApplyTimeMode(previous), () => ApplyTimeMode(mode));
            Canvas.ConformToFrames();
            CurveHistory.ConformToFrames(Canvas.Viewport);
        });
        KeySelection.Clear();
    }

    static void ApplyTimeMode(int mode)
    {
        _frameRateIndex = mode;
        Canvas.Viewport.SnapToFrames = TimeModes[mode].HasValue;
        if (TimeModes[mode] is { } rate)
        {
            Canvas.Viewport.FrameRate = rate;
        }
    }

    static void Undo()
    {
        History.Undo();
        ClearSelections();
    }

    static void Redo()
    {
        History.Redo();
        ClearSelections();
    }

    static void DeleteSelection() => UndoStack.Group(static () =>
    {
        History.Execute(static document => TimelineEdits.Delete(document, Canvas.Selection));
        CurveHistory.Delete(KeySelection);
        Canvas.Selection.Clear();
    });

    static void AddMarker() => History.Execute(static document => document with
    {
        Markers = document.Markers.Add(new TimelineMarker
        {
            Name = $"Marker {document.Markers.Length + 1}",
            Time = Canvas.Viewport.Quantize(_playhead)
        })
    });

    static void FitProject()
    {
        UpdateProjectBounds();
        CurveEditor.Frame();
        Canvas.Fit(History.Document, _curveRange);
        Canvas.Viewport.VerticalOffset = 0;
    }

    static void ClearSelections()
    {
        Canvas.Selection.Clear();
        KeySelection.Clear();
    }
}
