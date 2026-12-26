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
        DopeSheet =
        true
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
        _playhead = Transport.Position;
        Canvas.PlayheadTime = _playhead;
        UpdateCurveSources();
        Scene.Evaluate(Runtime, History.Document, _playhead);
        if (Transport.IsPlaying)
        {
            gui.RequestFrame();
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
        _playhead = Transport.Position;
        Canvas.PlayheadTime = _playhead;
    }

    static void HandleTransport(TimelineTransportRequest request)
    {
        if (request == TimelineTransportRequest.Stop)
        {
            Transport.Stop();
        }
        else
        {
            Transport.TogglePlayback();
        }
        _playhead = Transport.Position;
        Canvas.PlayheadTime = _playhead;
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

    static TimelineProgram CreateRuntime()
    {
        var program = new TimelineProgram();
        var active = new TimelineChannel<bool>("active",
            new PropertyBinding<bool>(static value => Scene.Active = value), TimelineBlend.Discrete);
        PositionChannel.SetSource("position", PositionLanes.Resolve(PositionLanes.Channels));
        active.SetSource("active", new TimelineCurve<bool>(
            [BoolKey(0, true), BoolKey(5.5, false), BoolKey(6, true)], TimelineSemantics.Discrete<bool>()));
        ScaleChannel.SetSource("scale-accent", ScalarCurve((0, 1.8), (6, 1.8)));
        program.AddChannel(PositionChannel);
        program.AddChannel(ScaleChannel);
        program.AddChannel(RotationChannel);
        program.AddChannel(active);
        return program;
    }

    static TimelineCurveEditorHistory CreateCurveHistory() => new(
    [
        .. PositionLanes.Channels,
        new TimelineCurveChannel(Guid.NewGuid(), "Scale", ScalarCurve((0, 0.8), (2, 1.35), (4, 0.9), (6, 0.8))),
        new TimelineCurveChannel(Guid.NewGuid(), "Rotation", ScalarCurve((0, 0), (2, 1.2), (4, 3.1), (6, 0)))
    ], UndoStack);

    static TimelineCurve<double> ScalarCurve(params (double Time, double Value)[] values) => new(
        values.Select(static value => ScalarKey(value.Time, value.Value)), TimelineSemantics.Scalar);

    static TimelineKeyframe<Vector3> VectorKey(double time, float x, float y) => new(
        TimelineTime.FromSeconds(time), new Vector3(x, y, 0), Vector3.Zero, Vector3.Zero);
    static TimelineKeyframe<double> ScalarKey(double time, double value) => new(TimelineTime.FromSeconds(time),
        value, 0, 0);
    static TimelineKeyframe<bool> BoolKey(double time, bool value) => new(
        TimelineTime.FromSeconds(time), value, false, false, TimelineInterpolation.Step);

    static TimelineDocument CreateDocument()
    {
        static TimelineTime At(double seconds)
        {
            return TimelineTime.FromSeconds(seconds);
        }

        return new TimelineDocument
        {
            Tracks =
            [
                new TimelineTrack
                {
                    Name = "Transform",
                    Children =
                    [
                        new TimelineTrack { Name = "Position · Vector3", Clips = [Clip("Position", "position",
                            "position", 0, 6)] },
                        new TimelineTrack { Name = "Scale · float", Clips = [Clip("Scale", "scale", "scale", 0, 6)] },
                        new TimelineTrack { Name = "Scale accent", Clips = [Clip("Scale accent", "scale",
                            "scale-accent", 1.5, 3) with { Weight = 0.75, FadeIn = At(0.5), FadeOut = At(0.5) }] },
                        new TimelineTrack { Name = "Rotation · float", Clips = [Clip("Rotation", "rotation",
                            "rotation", 0, 6)] }
                    ]
                },
                new TimelineTrack { Name = "Active · bool", Clips = [Clip("Activation", "active", "active", 0, 6)] }
            ],
            Markers = [new TimelineMarker { Name = "Take start", Time = At(0) },
                new TimelineMarker { Name = "Turn", Time = At(2) }, new TimelineMarker { Name = "Hide", Time =
                    At(5.5) }]
        };
    }

    static TimelineClip Clip(string name, string binding, string payload, double start, double duration) => new()
    {
        Name = name,
        BindingKey = binding,
        PayloadKey = payload,
        Start = TimelineTime.FromSeconds(start),
        Duration = TimelineTime.FromSeconds(duration)
    };

    static void DrawScene(Gui gui, Rect area)
    {
        if (gui.Pass != Pass.Pass2Render)
        {
            return;
        }

        var palette = gui.ResolvePart("timeline-demo-stage");
        var ink = palette.GetColor("color") ?? Color.White;
        var stroke = palette.GetColor("stroke") ?? Color.CornflowerBlue;
        gui.DrawRectFilled(area, palette.GetColor("background-color") ?? Color.FromRgba(0x181C26FF));
        var center = new Vector2(area.X + area.W / 2 + Scene.Position.X, area.Y + area.H / 2 + Scene.Position.Y);
        if (!Scene.Active) { gui.DrawText("Object inactive", 16, ink); return; }
        var half = 38 * Scene.Scale;
        var rotation = Matrix3x2.CreateRotation(Scene.Rotation);
        var corners = new[] { new Vector2(-half, -half), new Vector2(half, -half),
            new Vector2(half, half), new Vector2(-half, half) }
            .Select(point => Vector2.Transform(point, rotation) + center).ToArray();
        for (var i = 0; i < corners.Length; i++)
        {
            gui.DrawLine(corners[i], corners[(i + 1) % corners.Length], stroke, 4);
        }

        gui.DrawCircleFilled(center, 5, ink);
    }

    static string Format(Vector2 value) => $"({value.X:0}, {value.Y:0})";

    sealed class PropertyBinding<T>(Action<T> setter) : ITimelineBinding<T>
    {
        /// <summary>Applies the value to the scene.</summary>
        public void Apply(T value) => setter(value);
    }
}
