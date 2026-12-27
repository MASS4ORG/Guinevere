using System.Collections.Immutable;
using System.Numerics;
using Guinevere;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Example05;

/// <summary>Shows a bound, animated scene beside editable timeline and curve views.</summary>
public static partial class Program
{
    static readonly TimelineUndoStack UndoStack = new();
    static readonly TimelineHistory History = new(CreateDocument(), undoStack: UndoStack);
    static readonly TimelineCanvas Canvas = new() { History = History };
    internal static bool IsPlaying => Transport.IsPlaying;
    static readonly SceneTransport Transport = new(TimeProvider.System, new TimelineTime(6, 1));
    static readonly ScenePreview Scene = new();
    static readonly TimelineVectorCurveChannels PositionLanes = new("Position", new TimelineCurve<Vector3>(
        [VectorKey(0, -70, 0), VectorKey(2, 70, -18), VectorKey(4, 25, 40), VectorKey(6, -70, 0)],
        TimelineSemantics.Vector3));
    static readonly TimelineChannel<Vector3> PositionChannel = new("position", new PropertyBinding<Vector3>(static value
        => Scene.Position = new(value.X, value.Y)), TimelineBlend.Vector);
    static readonly TimelineChannel<double> ScaleChannel = new("scale", new PropertyBinding<double>(static value
        => Scene.Scale = (float)value), TimelineBlend.Scalar);
    static readonly TimelineChannel<double> RotationChannel = new("rotation", new PropertyBinding<double>(static value
        => Scene.Rotation = (float)value), TimelineBlend.Scalar);
    static readonly TimelineProgram Runtime = CreateRuntime();
    static readonly TimelineCurveEditorHistory CurveHistory = CreateCurveHistory();
    static readonly TimelineKeySelection KeySelection = [];
    static readonly TimelineCurveEditor CurveEditor = new(CurveHistory, Canvas.Viewport, KeySelection);
    static readonly TimelineCurveEditor DopeSheet = new(CurveHistory, Canvas.Viewport, KeySelection)
    {
        DopeSheet = true
    };
    static TimelineTime _playhead;
    static ImmutableArray<TimelineCurveChannel> _registeredCurves = [];
    static TimelineDocument? _boundsDocument;
    static ImmutableArray<TimelineCurveChannel> _boundsChannels;
    static TimelineRange? _curveRange;

    /// <summary>Starts the Silk.NET timeline example.</summary>
    public static void Main()
    {
        var gui = new Gui();
        using var window = new GuiWindow(gui, width: 1280, height: 900, title: "Guinevere Timeline");
        window.RunGui(() => Draw(gui));
    }

    /// <summary>Synchronizes authored curve sources and evaluates the scene once per host GUI frame.</summary>
    public static void UpdateFrame(Gui gui)
    {
        ref var evaluatedFrame = ref gui.GetValue(-1L, "timeline-demo-evaluated-frame");
        if (evaluatedFrame == gui.FrameNumber)
        {
            return;
        }

        evaluatedFrame = gui.FrameNumber;
        UpdateProjectBounds();
        SyncPlayhead();
        UpdateCurveSources();
        Scene.Evaluate(Runtime, History.Document, _playhead);
        if (Transport.IsPlaying)
        {
            gui.RequestFrame();
        }
    }

    // With a fixed frame rate the displayed and evaluated time is always a whole frame.
    static void SyncPlayhead()
    {
        _playhead = Canvas.Viewport.Quantize(Transport.Position);
        Canvas.PlayheadTime = _playhead;
        foreach (var editor in (ReadOnlySpan<TimelineCurveEditor>)[CurveEditor, DopeSheet])
        {
            editor.PlayheadTime = _playhead;
            editor.TimeFormat = Canvas.TimeFormat;
            editor.SampleRate = Canvas.SampleRate;
        }
    }

    static void UpdateProjectBounds()
    {
        var document = History.Document;
        var channels = CurveHistory.Channels;
        if (ReferenceEquals(document, _boundsDocument) && channels.Equals(_boundsChannels))
        {
            return;
        }

        _boundsDocument = document;
        _boundsChannels = channels;
        _curveRange = CurveBounds(channels);
        var projectEnd = TrackEnds(document.Tracks)
            .Concat(document.Markers.Select(static marker => marker.Time))
            .Concat(document.Regions.Select(static region => region.Range.End))
            .Append(_curveRange?.End ?? TimelineTime.Zero)
            .Max();
        Transport.SetDuration(projectEnd);
    }

    static TimelineRange? CurveBounds(ImmutableArray<TimelineCurveChannel> channels)
    {
        if (channels.IsEmpty)
        {
            return null;
        }

        var first = channels.Min(static channel => channel.Curve.Keys[0].Time);
        var last = channels.Max(static channel => channel.Curve.Keys[^1].Time);
        return new TimelineRange(first, last - first);
    }

    static IEnumerable<TimelineTime> TrackEnds(IEnumerable<TimelineTrack> tracks) => tracks.SelectMany(static track =>
        track.Clips.Select(static clip => clip.Range.End).Concat(TrackEnds(track.Children)));

    static void Scrub(TimelineTime time)
    {
        Transport.Seek(time);
        SyncPlayhead();
    }

    static void HandleTransport(TimelineTransportRequest request)
    {
        if (request == TimelineTransportRequest.Stop)
        {
            Transport.Stop();
        }
        else
        {
            Transport.TogglePlayback(Canvas.Viewport.Quantize);
        }
        SyncPlayhead();
    }

    static void StepFrame(int direction) =>
        Scrub(Canvas.Viewport.Quantize(_playhead + Canvas.Viewport.FrameRate.AtFrame(direction)));

    static void GoToEnd()
    {
        Transport.Pause();
        Scrub(Canvas.Viewport.Quantize(Transport.Duration));
    }

    static void UpdateCurveSources()
    {
        var channels = CurveEditor.IsEditing ? CurveEditor.PreviewChannels :
            DopeSheet.IsEditing ? DopeSheet.PreviewChannels : CurveHistory.Channels;
        if (channels.SequenceEqual(_registeredCurves))
        {
            return;
        }

        var scale = channels.Single(static channel => channel.Name == "Scale");
        var rotation = channels.Single(static channel => channel.Name == "Rotation");
        ScaleChannel.SetSource("scale", scale.Curve);
        RotationChannel.SetSource("rotation", rotation.Curve);
        PositionChannel.SetSource("position", PositionLanes.Resolve(channels));
        _registeredCurves = channels;
    }

    sealed class PropertyBinding<T>(Action<T> setter) : ITimelineBinding<T>
    {
        /// <summary>Applies the value to the scene.</summary>
        public void Apply(T value) => setter(value);
    }
}
