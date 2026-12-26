using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;
/// <summary>Tests editing foundation behavior.</summary>

public class EditingFoundationTests
{
    /// <summary>Verifies that failed Edit Is Atomic And Undo Redo Restore Document.</summary>
    [Fact]
    public void FailedEditIsAtomicAndUndoRedoRestoreDocument()
    {
        var clip = new TimelineClip { Duration = new TimelineTime(2, 1) };
        var initial = new TimelineDocument { Tracks = [new TimelineTrack { Clips = [clip] }] };
        var history = new TimelineHistory(initial);
        Assert.Throws<ArgumentOutOfRangeException>(() => history.Execute(d => TimelineEdits.TrimEnd(d, [clip.Id],
            new TimelineTime(-1, 1))));
        Assert.Same(initial, history.Document);
        history.Execute(d => TimelineEdits.Move(d, [clip.Id], new TimelineTime(1, 1)));
        Assert.True(history.Undo());
        Assert.Same(initial, history.Document);
        Assert.True(history.Redo());
        Assert.Equal(new TimelineTime(1, 1), history.Document.Tracks[0].Clips[0].Start);
    }
}
