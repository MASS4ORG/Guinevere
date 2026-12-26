using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks the host boundary between clip evaluation, typed curves and binding writes.</summary>
public sealed class ProgramTests
{
    /// <summary>Edits affect preview through exact source time and weighted overlapping clips.</summary>
    [Fact]
    public void EditedClipsDriveTypedBoundValues()
    {
        var binding = new Binding<double>();
        var channel = new TimelineChannel<double>("value", binding, TimelineBlend.Scalar);
        channel.SetSource("ramp", Curve(0, 10));
        channel.SetSource("constant", Curve(20, 20));
        var ramp = Clip("value", "ramp");
        var constant = Clip("value", "constant") with { Weight = 3 };
        var history = new TimelineHistory(new TimelineDocument
        {
            Tracks = [new TimelineTrack { Clips = [ramp, constant] }]
        });
        var program = new TimelineProgram();
        program.AddChannel(channel);
        program.Evaluate(history.Document, TimelineTime.FromSeconds(5));
        Assert.Equal(16.25, binding.Value, 8);
        history.Execute(document => TimelineEdits.Move(document, [constant.Id], TimelineTime.FromSeconds(10)));
        program.Evaluate(history.Document, TimelineTime.FromSeconds(5));
        Assert.Equal(5, binding.Value, 8);
        Assert.True(history.Undo());
        program.Evaluate(history.Document, TimelineTime.FromSeconds(5));
        Assert.Equal(16.25, binding.Value, 8);
    }

    /// <summary>Payload resolution completes for all destinations before the first host write.</summary>
    [Fact]
    public void MissingPayloadDoesNotPartiallyApplyBindings()
    {
        var first = new Binding<double>();
        var second = new Binding<double>();
        var valid = new TimelineChannel<double>("first", first, TimelineBlend.Scalar);
        valid.SetSource("known", Curve(1, 1));
        var invalid = new TimelineChannel<double>("second", second, TimelineBlend.Scalar);
        var program = new TimelineProgram();
        program.AddChannel(valid);
        program.AddChannel(invalid);
        var document = new TimelineDocument
        {
            Tracks = [new TimelineTrack { Clips = [Clip("first", "known"), Clip("second", "missing")] }]
        };
        Assert.Throws<KeyNotFoundException>(() => program.Evaluate(document, TimelineTime.Zero));
        Assert.Equal(0, first.Writes);
        Assert.Equal(0, second.Writes);
    }

    /// <summary>Muted and inactive clips leave host state unchanged.</summary>
    [Fact]
    public void InactiveChannelsDoNotWriteAndDiscreteStatesSwitchAtKeys()
    {
        var binding = new Binding<string>();
        var channel = new TimelineChannel<string>("state", binding, TimelineBlend.Discrete);
        channel.SetSource("states", new TimelineCurve<string>(
            [new(TimelineTime.Zero, "idle", "", ""), new(TimelineTime.FromSeconds(2), "ready", "", "")],
            TimelineSemantics.Discrete<string>()));
        var program = new TimelineProgram();
        program.AddChannel(channel);
        var track = new TimelineTrack { Clips = [Clip("state", "states")] };
        var document = new TimelineDocument { Tracks = [track] };
        program.Evaluate(document, TimelineTime.FromSeconds(1));
        Assert.Equal("idle", binding.Value);
        program.Evaluate(document, TimelineTime.FromSeconds(2));
        Assert.Equal("ready", binding.Value);
        program.Evaluate(document with { Tracks = [track with { IsMuted = true }] }, TimelineTime.FromSeconds(1));
        program.Evaluate(document, TimelineTime.FromSeconds(10));
        Assert.Equal(2, binding.Writes);
    }

    /// <summary>Rejects conflicting target registrations and permits source replacement.</summary>
    [Fact]
    public void RegistrationAndSourceLifetimeAreExplicit()
    {
        var binding = new Binding<double>();
        var channel = new TimelineChannel<double>("value", binding, TimelineBlend.Scalar);
        channel.SetSource("curve", Curve(1, 1));
        channel.SetSource("curve", Curve(2, 2));
        var program = new TimelineProgram();
        program.AddChannel(channel);
        Assert.Throws<ArgumentException>(() => program.AddChannel(channel));
        program.Evaluate(new TimelineDocument { Tracks = [new TimelineTrack { Clips = [Clip("value", "curve")] }] },
            TimelineTime.Zero);
        Assert.Equal(2, binding.Value, 8);
        Assert.True(channel.RemoveSource("curve"));
        Assert.False(channel.RemoveSource("curve"));
    }

    static TimelineCurve<double> Curve(double first, double last) => new(
        [new(TimelineTime.Zero, first, 0, 0), new(TimelineTime.FromSeconds(10), last, 0, 0)],
        TimelineSemantics.Scalar);

    static TimelineClip Clip(string binding, string payload) => new()
    {
        BindingKey = binding,
        PayloadKey = payload,
        Duration = TimelineTime.FromSeconds(10)
    };

    sealed class Binding<T> : ITimelineBinding<T>
    {
        /// <summary>Gets or sets the test state.</summary>
        public T Value { get; private set; } = default!;
        /// <summary>Gets or sets the test state.</summary>
        public int Writes { get; private set; }
        /// <summary>Implements the test binding or validation contract.</summary>
        public void Apply(T value)
        {
            Value = value;
            Writes++;
        }
    }
}
