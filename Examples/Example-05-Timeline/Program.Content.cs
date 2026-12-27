using System.Numerics;
using Guinevere;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Example05;

/// <summary>Authors the in-code demonstration project: tracks, curves, markers and their colors.</summary>
public static partial class Program
{
    static readonly Color Neutral = Color.FromRgba(0x9298A4FF);
    static readonly Color PositionColor = Color.FromRgba(0x3F8FD8FF);
    static readonly Color ScaleColor = Color.FromRgba(0x2E9E8AFF);
    static readonly Color AccentColor = Color.FromRgba(0x62C4B0FF);
    static readonly Color RotationColor = Color.FromRgba(0xC4861FFF);
    static readonly Color ActiveColor = Color.FromRgba(0x9B6FD4FF);
    static readonly Color[] AxisColors =
        [Color.FromRgba(0xD9534AFF), Color.FromRgba(0x4C9F45FF), Color.FromRgba(0x3F7FE0FF)];

    static Color? TrackColor(TimelineTrack track) => track.Name switch
    {
        "Transform" => Neutral,
        "Position · Vector3" => PositionColor,
        "Scale · float" => ScaleColor,
        "Scale accent" => AccentColor,
        "Rotation · float" => RotationColor,
        "Active · bool" => ActiveColor,
        _ => null
    };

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
        .. PositionLanes.Channels.Select(static (channel, axis) => channel with { Color = AxisColors[axis] }),
        new TimelineCurveChannel(Guid.NewGuid(), "Scale", ScalarCurve((0, 0.8), (2, 1.35), (4, 0.9), (6, 0.8)))
        {
            Color = ScaleColor
        },
        new TimelineCurveChannel(Guid.NewGuid(), "Rotation", ScalarCurve((0, 0), (2, 1.2), (4, 3.1), (6, 0)))
        {
            Color = RotationColor
        }
    ], UndoStack);

    static TimelineCurve<double> ScalarCurve(params (double Time, double Value)[] values) => new(
        values.Select(static value => ScalarKey(value.Time, value.Value)), TimelineSemantics.Scalar);

    static TimelineKeyframe<Vector3> VectorKey(double time, float x, float y) => new(
        TimelineTime.FromSeconds(time), new Vector3(x, y, 0), Vector3.Zero, Vector3.Zero);

    static TimelineKeyframe<double> ScalarKey(double time, double value) => new(TimelineTime.FromSeconds(time),
        value, 0, 0);

    static TimelineKeyframe<bool> BoolKey(double time, bool value) => new(
        TimelineTime.FromSeconds(time), value, false, false, TimelineInterpolation.Step);

    static TimelineDocument CreateDocument() => new()
    {
        Tracks =
        [
            new TimelineTrack
            {
                Name = "Transform",
                Children =
                [
                    Track("Position · Vector3", Clip("Position", "position", "position", 0, 6)),
                    Track("Scale · float", Clip("Scale", "scale", "scale", 0, 6)),
                    Track("Scale accent", Clip("Scale accent", "scale", "scale-accent", 1.5, 3) with
                    {
                        Weight = 0.75,
                        FadeIn = TimelineTime.FromSeconds(0.5),
                        FadeOut = TimelineTime.FromSeconds(0.5)
                    }),
                    Track("Rotation · float", Clip("Rotation", "rotation", "rotation", 0, 6))
                ]
            },
            Track("Active · bool", Clip("Activation", "active", "active", 0, 6))
        ],
        Markers = [Marker("Take start", 0), Marker("Turn", 2), Marker("Hide", 5.5)]
    };

    static TimelineTrack Track(string name, TimelineClip clip) => new() { Name = name, Clips = [clip] };

    static TimelineMarker Marker(string name, double time) =>
        new() { Name = name, Time = TimelineTime.FromSeconds(time) };

    static TimelineClip Clip(string name, string binding, string payload, double start, double duration) => new()
    {
        Name = name,
        BindingKey = binding,
        PayloadKey = payload,
        Start = TimelineTime.FromSeconds(start),
        Duration = TimelineTime.FromSeconds(duration)
    };
}
