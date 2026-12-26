using Example05;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks that the scene sample evaluates each seek from its authored baseline.</summary>
public sealed class ScenePreviewTests
{
    /// <summary>Removing an activation clip restores the scene rather than retaining the previous seek value.</summary>
    [Fact]
    public void InactiveAndRemovedClipsRestoreThePreviewBaseline()
    {
        var scene = new ScenePreview();
        var channel = new TimelineChannel<bool>("active", new Activation(scene), TimelineBlend.Discrete);
        channel.SetSource("off", new TimelineCurve<bool>([new(TimelineTime.Zero, false, false, false)],
            TimelineSemantics.Discrete<bool>()));
        var program = new TimelineProgram();
        program.AddChannel(channel);
        var document = new TimelineDocument
        {
            Tracks = [new TimelineTrack { Clips = [new TimelineClip
            {
                Duration = TimelineTime.FromSeconds(1), BindingKey = "active", PayloadKey = "off"
            }] }]
        };
        scene.Evaluate(program, document, TimelineTime.FromSeconds(0.5));
        Assert.False(scene.Active);
        scene.Evaluate(program, new TimelineDocument(), TimelineTime.Zero);
        Assert.True(scene.Active);
        scene.Position = new Vector2(4, 5);
        scene.Scale = 3;
        scene.Rotation = 2;
        scene.Evaluate(program, document, TimelineTime.FromSeconds(2));
        Assert.Equal(Vector2.Zero, scene.Position);
        Assert.Equal(1, scene.Scale);
        Assert.Equal(0, scene.Rotation);
        Assert.True(scene.Active);
    }

    sealed class Activation(ScenePreview scene) : ITimelineBinding<bool>
    {
        /// <summary>Applies the activation channel to the scene sample.</summary>
        public void Apply(bool value) => scene.Active = value;
    }
}
