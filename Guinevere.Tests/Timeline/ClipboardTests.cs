using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks atomic cross-track editing and clip clipboard behavior.</summary>
public sealed class ClipboardTests
{
    /// <summary>Moves clips with exact offsets and restores the document in one undo.</summary>
    [Fact]
    public void MoveAcrossTracksIsOneUndoableEdit()
    {
        var first = new TimelineClip { Start = new TimelineTime(1, 3), Duration = new TimelineTime(1, 1) };
        var second = new TimelineClip { Start = new TimelineTime(2, 3), Duration = new TimelineTime(1, 1) };
        var destination = new TimelineTrack();
        var document = new TimelineDocument
        {
            Tracks = [new TimelineTrack { Clips = [first] }, new TimelineTrack { Clips = [second] }, destination]
        };
        var history = new TimelineHistory(document);
        history.Execute(d => TimelineClipboard.MoveToTrack(d, [first.Id, second.Id], destination.Id,
            new TimelineTime(1, 6)));

        Assert.Empty(history.Document.Tracks[0].Clips);
        Assert.Empty(history.Document.Tracks[1].Clips);
        Assert.Equal(first.Id, history.Document.Tracks[2].Clips[0].Id);
        Assert.Equal(new TimelineTime(1, 2), history.Document.Tracks[2].Clips[0].Start);
        Assert.Equal(new TimelineTime(5, 6), history.Document.Tracks[2].Clips[1].Start);
        Assert.True(history.Undo());
        Assert.Same(document, history.Document);
        Assert.False(history.CanUndo);
    }

    /// <summary>Copies from locked tracks and creates fresh identities on each paste.</summary>
    [Fact]
    public void ClipboardCopiesLockedClipsWithFreshIds()
    {
        var clip = new TimelineClip
        {
            Start = new TimelineTime(1, 3),
            Duration = new TimelineTime(1, 1),
            PayloadKey = "asset"
        };
        var target = new TimelineTrack();
        var document = new TimelineDocument { Tracks = [new TimelineTrack { IsLocked = true, Clips = [clip] }, target] };
        var clipboard = TimelineClipboard.Copy(document, [clip.Id]);
        var pasted = clipboard.Paste(document, target.Id, new TimelineTime(1, 6));
        pasted = clipboard.Paste(pasted, target.Id, new TimelineTime(1, 6));
        var copies = pasted.Tracks[1].Clips;
        Assert.Equal(2, copies.Length);
        Assert.NotEqual(clip.Id, copies[0].Id);
        Assert.NotEqual(copies[0].Id, copies[1].Id);
        Assert.Equal(new TimelineTime(1, 2), copies[0].Start);
        Assert.Equal("asset", copies[0].PayloadKey);
    }

    /// <summary>Rejects locked ancestors, missing selections, and rejected policy edits without changing history.</summary>
    [Fact]
    public void FailedMovesAndPolicyLeaveHistoryUnchanged()
    {
        var clip = new TimelineClip { Duration = new TimelineTime(1, 1) };
        var child = new TimelineTrack();
        var document = new TimelineDocument
        {
            Tracks = [new TimelineTrack { Clips = [clip] }, new TimelineTrack { IsLocked = true, Children = [child] }]
        };
        var history = new TimelineHistory(document, new RejectPolicy());
        Assert.Throws<InvalidOperationException>(() => history.Execute(d =>
            TimelineClipboard.MoveToTrack(d, [clip.Id], child.Id, TimelineTime.Zero)));
        Assert.Throws<ArgumentException>(() => TimelineClipboard.Copy(document, [Guid.NewGuid()]));
        Assert.Throws<InvalidOperationException>(() => history.Execute(d => TimelineEdits.Move(d, [clip.Id],
            new TimelineTime(1, 1))));
        Assert.Same(document, history.Document);
        Assert.False(history.CanUndo);
    }

    sealed class RejectPolicy : ITimelineEditPolicy
    {
        public void Validate(TimelineDocument before, TimelineDocument after) => throw new InvalidOperationException();
    }

    /// <summary>Preserves nested source tracks after the original clips are deleted.</summary>
    [Fact]
    public void PasteRestoresSnapshotOnOriginalNestedTracks()
    {
        var clip = new TimelineClip { Start = new TimelineTime(1, 3), Duration = new TimelineTime(1, 1) };
        var child = new TimelineTrack { Clips = [clip] };
        var document = new TimelineDocument { Tracks = [new TimelineTrack { Children = [child] }] };
        var clipboard = TimelineClipboard.Copy(document, [clip.Id]);
        var deleted = TimelineEdits.Delete(document, [clip.Id]);
        var pasted = clipboard.Paste(deleted, new TimelineTime(1, 6));
        var copy = Assert.Single(pasted.Tracks[0].Children[0].Clips);
        Assert.Equal(clip.Start, clipboard.Origin);
        Assert.Equal(clip, Assert.Single(clipboard.Clips));
        Assert.Equal(new TimelineTime(1, 2), copy.Start);
        Assert.NotEqual(clip.Id, copy.Id);
        Assert.Throws<ArgumentException>(() => clipboard.Paste(new TimelineDocument(), TimelineTime.Zero));
        var locked = deleted with { Tracks = [deleted.Tracks[0] with { IsLocked = true }] };
        Assert.Throws<InvalidOperationException>(() => clipboard.Paste(locked, TimelineTime.Zero));
        Assert.Throws<InvalidOperationException>(() => TimelineClipboard.MoveToTrack(
            document with { Tracks = [document.Tracks[0] with { IsLocked = true }] }, [clip.Id], child.Id,
            TimelineTime.Zero));
        var empty = TimelineClipboard.Copy(document, []);
        Assert.Empty(empty.Clips);
        Assert.Equal(TimelineTime.Zero, empty.Origin);
        Assert.Same(document, empty.Paste(document, TimelineTime.Zero));
    }
}
