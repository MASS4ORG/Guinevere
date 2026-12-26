using System.Collections.Immutable;
using System.Diagnostics;
using System.Numerics;
using Guinevere;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Example05;

/// <summary>Shows a bound, animated scene beside editable timeline and curve views.</summary>
public static class Program
{
    static readonly TimelineHistory History = new(CreateDocument());
    static readonly TimelineCanvas Canvas = new() { History = History };
    static readonly Stopwatch Transport = new();
    static readonly ScenePreview Scene = new();
    static readonly TimelineChannel<double> ScaleChannel = new("scale", new PropertyBinding<double>(static value
        => Scene.Scale = (float)value), TimelineBlend.Scalar);
    static readonly TimelineChannel<double> RotationChannel = new("rotation", new PropertyBinding<double>(static value
        => Scene.Rotation = (float)value), TimelineBlend.Scalar);
    static readonly TimelineProgram Runtime = CreateRuntime();
    static readonly TimelineCurveEditorHistory CurveHistory = CreateCurveHistory();
    static readonly TimelineKeySelection KeySelection = new();
    static readonly TimelineCurveEditor CurveEditor = new(CurveHistory, Canvas.Viewport, KeySelection);
    static readonly TimelineCurveEditor DopeSheet = new(CurveHistory, Canvas.Viewport, KeySelection)
    {
        DopeSheet =
        true
    };
    static bool _playing;
    static double _playhead;
    static double _transportStart;
    static long _evaluatedFrame = -1;
    static ImmutableArray<TimelineCurveChannel> _registeredCurves = [];

    /// <summary>Starts the Silk.NET timeline example.</summary>
    public static void Main()
    {
        Canvas.ScrubRequested = Scrub;
        Canvas.TransportRequested = HandleTransport;
        var gui = new Gui();
        using var window = new GuiWindow(gui);
        window.RunGui(() =>
        {
            UpdateFrame(gui);
            using var root = gui.Node().Expand().Direction(Axis.Vertical).Enter();
            using (gui.Node().Height(44).Direction(Axis.Horizontal).Enter())
            {
                if (gui.Button(_playing ? "Pause" : "Play", id: "transport").Width(84).Clicked)
                {
                    HandleTransport(TimelineTransportRequest.PlayPause);
                }

                if (gui.Button("Start", id: "start").Width(70).Clicked)
                {
                    HandleTransport(TimelineTransportRequest.Stop);
                }

                if (gui.Button("Move clip +0.25 s", id: "move-clip").Width(130).Clicked && Canvas.Selection.Count > 0)
                {
                    History.Execute(document => TimelineEdits.Move(document, Canvas.Selection,
                        TimelineTime.FromSeconds(0.25)));
                }

                if (gui.Button("Duplicate", id: "duplicate-clip").Width(90).Clicked && Canvas.Selection.Count > 0)
                {
                    Canvas.DuplicateSelection();
                }

                if (gui.Button("Delete", id: "delete-clip").Width(70).Clicked && Canvas.Selection.Count > 0)
                {
                    History.Execute(document => TimelineEdits.Delete(document, Canvas.Selection));
                    Canvas.Selection.Clear();
                }
                if (gui.Button("Add marker", id: "add-marker").Width(95).Clicked)
                {
                    History.Execute(document => document with
                    {
                        Markers = document.Markers.Add(new TimelineMarker
                        {
                            Name = $"Marker {document.Markers.Length + 1}",
                            Time = TimelineTime.FromSeconds(_playhead)
                        })
                    });
                }

                gui.DrawText($"{_playhead:0.00} s  ·  {(_playing ? "playing" : "paused")}", 14, Color.White);
            }
            using (gui.Node().Height(36).Direction(Axis.Horizontal).Enter())
            {
                if (gui.Button("Copy").Width(70).Clicked) { Canvas.CopySelection(); }
                if (gui.Button("Paste").Width(70).Clicked) { Canvas.PasteSelection(); }
                if (gui.Button("Split").Width(70).Clicked) { Canvas.SplitSelection(); }
                if (gui.Button(Canvas.ClipTool == TimelineClipTool.Slip ? "Tool: Slip" : "Tool: Move")
                    .Width(100).Clicked)
                {
                    Canvas.ClipTool = Canvas.ClipTool == TimelineClipTool.Slip ? TimelineClipTool.Move :
                        TimelineClipTool.Slip;
                }
                if (gui.Button(Canvas.TimeFormat == TimelineTimeFormat.Timecode ? "Timecode" : "Seconds")
                    .Width(100).Clicked)
                {
                    Canvas.TimeFormat = Canvas.TimeFormat == TimelineTimeFormat.Timecode ? TimelineTimeFormat.Seconds :
                        TimelineTimeFormat.Timecode;
                }
            }
            using var body = gui.Node().Expand().Direction(Axis.Horizontal).Enter();
            using (gui.Node().Width(330).Expand().Direction(Axis.Vertical).Enter())
            {
                gui.DrawText("Scene preview", 18, Color.White);
                gui.DrawText("Position  " + Format(Scene.Position), 14, Color.White);
                gui.DrawText($"Scale      {Scene.Scale:0.00}×", 14, Color.White);
                gui.DrawText($"Rotation   {Scene.Rotation * 180 / Math.PI:0}°", 14, Color.White);
                gui.DrawText(Scene.Active ? "Activation  active" : "Activation  hidden", 14, Color.White);
                var stage = gui.Node().Expand();
                using var stageScope = stage.Enter();
                DrawScene(gui, stage.Rect);
            }
            using (gui.Node().Expand().Direction(Axis.Vertical).Enter())
            {
                using (gui.Node().Expand().Enter())
                {
                    Canvas.Draw(gui, History.Document, id: "timeline");
                }

                using (gui.Node().Height(170).Enter())
                {
                    CurveEditor.Draw(gui, id: "curve-editor");
                }

                using (gui.Node().Height(100).Enter())
                {
                    DopeSheet.Draw(gui, id: "dope-sheet");
                }
            }
        });
    }

    /// <summary>Synchronizes authored curve sources and evaluates the scene once per host GUI frame.</summary>
    public static void UpdateFrame(Gui gui)
    {
        if (_evaluatedFrame == gui.FrameNumber)
        {
            return;
        }

        _evaluatedFrame = gui.FrameNumber;
        if (_playing)
        {
            _playhead = (_transportStart + Transport.Elapsed.TotalSeconds) % 6;
        }

        Canvas.Playhead = _playhead;
        UpdateCurveSources();
        Scene.Evaluate(Runtime, History.Document, TimelineTime.FromSeconds(_playhead));
        if (_playing)
        {
            gui.RequestFrame();
        }
    }

    static void Scrub(double seconds)
    {
        _playhead = Math.Clamp(seconds, 0, 6);
        if (_playing) { _transportStart = _playhead; Transport.Restart(); }
        Canvas.Playhead = _playhead;
    }

    static void HandleTransport(TimelineTransportRequest request)
    {
        if (request == TimelineTransportRequest.Stop)
        {
            _playhead = 0;
            _playing = false;
            Transport.Stop();
            Canvas.Playhead = _playhead;
            return;
        }
        if (_playing)
        {
            _transportStart = (_transportStart + Transport.Elapsed.TotalSeconds) % 6;
            _playhead = _transportStart;
            Transport.Stop();
            _playing = false;
        }
        else
        {
            _transportStart = _playhead;
            Transport.Restart();
            _playing = true;
        }
        Canvas.Playhead = _playhead;
    }

    static void UpdateCurveSources()
    {
        if (CurveHistory.Channels.SequenceEqual(_registeredCurves))
        {
            return;
        }

        var scale = CurveHistory.Channels.Single(static channel => channel.Name == "Scale");
        var rotation = CurveHistory.Channels.Single(static channel => channel.Name == "Rotation");
        ScaleChannel.SetSource("scale", scale.Curve);
        RotationChannel.SetSource("rotation", rotation.Curve);
        _registeredCurves = CurveHistory.Channels;
    }

    static TimelineProgram CreateRuntime()
    {
        var program = new TimelineProgram();
        var position = new TimelineChannel<Vector3>("position", new PropertyBinding<Vector3>(static value
            => Scene.Position = new(value.X, value.Y)), TimelineBlend.Vector);
        var active = new TimelineChannel<bool>("active",
            new PropertyBinding<bool>(static value => Scene.Active = value), TimelineBlend.Discrete);
        position.SetSource("position", new TimelineCurve<Vector3>(
            [VectorKey(0, -70, 0), VectorKey(2, 70, -18), VectorKey(4, 25, 40), VectorKey(6, -70, 0)],
                TimelineSemantics.Vector3));
        active.SetSource("active", new TimelineCurve<bool>(
            [BoolKey(0, true), BoolKey(5.26, false), BoolKey(6, true)], TimelineSemantics.Discrete<bool>()));
        ScaleChannel.SetSource("scale-accent", ScalarCurve((0, 1.8), (6, 1.8)));
        program.AddChannel(position);
        program.AddChannel(ScaleChannel);
        program.AddChannel(RotationChannel);
        program.AddChannel(active);
        return program;
    }

    static TimelineCurveEditorHistory CreateCurveHistory() => new(
    [
        new TimelineCurveChannel(Guid.NewGuid(), "Scale", ScalarCurve((0, 0.8), (2, 1.35), (4, 0.9), (6, 0.8))),
        new TimelineCurveChannel(Guid.NewGuid(), "Rotation", ScalarCurve((0, 0), (2, 1.2), (4, 3.1), (6, 0)))
    ]);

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
        static TimelineTime At(double seconds) => TimelineTime.FromSeconds(seconds);
        return new TimelineDocument
        {
            Tracks =
            [
                new TimelineTrack { Name = "Position · Vector2", Clips = [Clip("Position", "position", "position", 0,
                    6)] },
                new TimelineTrack { Name = "Scale · float", Clips = [Clip("Scale", "scale", "scale", 0, 6),
                    Clip("Scale accent", "scale", "scale-accent", 1.5, 3) with { Weight = 0.75 }] },
                new TimelineTrack { Name = "Rotation · float", Clips = [Clip("Rotation", "rotation", "rotation", 0,
                    6)] },
                new TimelineTrack { Name = "Active · bool", Clips = [Clip("Activation", "active", "active", 0, 6)] }
            ],
            Markers = [new TimelineMarker { Name = "Take start", Time = At(0) },
                new TimelineMarker { Name = "Turn", Time = At(2) }, new TimelineMarker { Name = "Hide", Time =
                    At(5.25) }]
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

        gui.DrawRectFilled(area, Color.FromRgba(0x181C26FF));
        var center = new Vector2(area.X + area.W / 2 + Scene.Position.X, area.Y + area.H / 2 + Scene.Position.Y);
        if (!Scene.Active) { gui.DrawText("Object inactive", 16, Color.Gray); return; }
        var half = 38 * Scene.Scale;
        var rotation = Matrix3x2.CreateRotation(Scene.Rotation);
        var corners = new[] { new Vector2(-half, -half), new Vector2(half, -half),
            new Vector2(half, half), new Vector2(-half, half) }
            .Select(point => Vector2.Transform(point, rotation) + center).ToArray();
        for (var i = 0; i < corners.Length; i++)
        {
            gui.DrawLine(corners[i], corners[(i + 1) % corners.Length], Color.CornflowerBlue, 4);
        }

        gui.DrawCircleFilled(center, 5, Color.White);
    }

    static string Format(Vector2 value) => $"({value.X:0}, {value.Y:0})";

    sealed class PropertyBinding<T>(Action<T> setter) : ITimelineBinding<T>
    {
        /// <summary>Applies the value to the scene.</summary>
        public void Apply(T value) => setter(value);
    }
}
