using Guinevere.Tests.Mocks;
using Guinevere.Timeline;
using MASS4.Timeline;

namespace Guinevere.Tests.Timeline;

/// <summary>Checks region and marker editing through history and the timeline surface.</summary>
public sealed class RegionTests
{
    /// <summary>Checks identity uniqueness across regions, markers and tracks.</summary>
    [Fact]
    public void RegionIdentityAndCollectionsAreValidated()
    {
        var region = new TimelineRegion { Name = "Same" };
        var other = new TimelineRegion { Name = "Same" };
        var document = new TimelineDocument { Regions = [region, other] };
        TimelineValidation.Validate(document);
        Assert.Throws<ArgumentException>(() => TimelineValidation.Validate(document with
        {
            Markers = [new TimelineMarker { Id = region.Id }]
        }));
        Assert.Throws<ArgumentException>(() => TimelineValidation.Validate(document with { Regions = default }));
        Assert.Throws<ArgumentException>(() => TimelineValidation.Validate(document with
        {
            Regions = [region with { Name = null! }]
        }));
        Assert.Throws<ArgumentException>(() => TimelineValidation.Validate(document with
        {
            Regions = [region with { Kind = (TimelineRegionKind)100 }]
        }));
        Assert.Throws<ArgumentException>(() => TimelineRegionEdits.AddRegion(document, region));
        Assert.Throws<ArgumentException>(() => TimelineRegionEdits.DeleteRegion(document, Guid.NewGuid()));
    }

    /// <summary>Marker additions and deletions restore their prior state in history.</summary>
    [Fact]
    public void MarkerEditsUndoAndRedo()
    {
        var marker = new TimelineMarker { Name = "Marker" };
        var history = new TimelineHistory(new TimelineDocument());
        history.Execute(d => TimelineRegionEdits.AddMarker(d, marker));
        history.Execute(d => TimelineRegionEdits.DeleteMarker(d, marker.Id));
        Assert.Empty(history.Document.Markers);
        Assert.True(history.Undo());
        Assert.Equal(marker, Assert.Single(history.Document.Markers));
        Assert.True(history.Redo());
        Assert.Empty(history.Document.Markers);
        Assert.Throws<ArgumentException>(() => TimelineRegionEdits.DeleteMarker(history.Document, marker.Id));
    }

    /// <summary>Region data survives serialization and edits can be undone.</summary>
    [Fact]
    public void RegionRoundTripAndHistory()
    {
        var region = new TimelineRegion
        {
            Name = "Loop",
            Kind = TimelineRegionKind.Loop,
            Range = new TimelineRange(new TimelineTime(1, 3), new TimelineTime(5, 3))
        };
        var history = new TimelineHistory(new TimelineDocument());
        history.Execute(d => TimelineRegionEdits.AddRegion(d, region));
        Assert.Equal(region, Assert.Single(TimelineJson.Deserialize(TimelineJson.Serialize(history.Document)).Regions));
        history.Execute(d => TimelineRegionEdits.UpdateRegion(d, region with { Name = "New" }));
        history.Execute(d => TimelineRegionEdits.DeleteRegion(d, region.Id));
        Assert.True(history.Undo());
        Assert.Equal("New", history.Document.Regions[0].Name);
        Assert.True(history.Undo());
        Assert.Equal(region, history.Document.Regions[0]);
    }

    /// <summary>Invalid ranges do not change the document or undo stack.</summary>
    [Fact]
    public void InvalidRangeLeavesHistoryUnchanged()
    {
        var region = new TimelineRegion { Range = new TimelineRange(TimelineTime.Zero, new TimelineTime(1, 1)) };
        var document = new TimelineDocument { Regions = [region] };
        var history = new TimelineHistory(document);
        Assert.Throws<ArgumentOutOfRangeException>(() => history.Execute(d => TimelineRegionEdits.UpdateRegion(d,
            region with { Range = new TimelineRange(TimelineTime.Zero, new TimelineTime(-1, 1)) })));
        Assert.Same(document, history.Document);
        Assert.False(history.CanUndo);
    }

    /// <summary>Markers drag once, then move by an exact rational frame on keyboard input.</summary>
    [Fact]
    public void MarkerDragAndFrameStepUseHistory()
    {
        using var harness = new FrameHarness(800, 300);
        var marker = new TimelineMarker { Time = new TimelineTime(1, 1) };
        var history = new TimelineHistory(new TimelineDocument { Markers = [marker] });
        var canvas = new TimelineCanvas { History = history, FrameRate = new TimelineFrameRate(30000, 1001) };
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, id: "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Input.MoveTo(new Vector2(300, 31));
        harness.Input.PressButton();
        harness.Frame(Draw);
        harness.Input.MoveTo(new Vector2(350, 31));
        harness.Frame(Draw);
        harness.Input.MoveTo(new Vector2(400, 31));
        harness.Frame(Draw);
        harness.Input.ReleaseButton();
        harness.Frame(Draw);
        Assert.Equal(new TimelineTime(2, 1), history.Document.Markers[0].Time);
        harness.Input.PressKey(KeyboardKey.Right);
        harness.Frame(Draw);
        harness.Input.ReleaseKey(KeyboardKey.Right);
        Assert.Equal(new TimelineTime(2, 1) + canvas.FrameRate.AtFrame(1), history.Document.Markers[0].Time);
        Assert.True(history.Undo());
        Assert.Equal(new TimelineTime(2, 1), history.Document.Markers[0].Time);
        Assert.True(history.Undo());
        Assert.Equal(marker, history.Document.Markers[0]);
        Assert.False(history.CanUndo);
    }

    /// <summary>Selecting a region permits exact frame movement and deletion.</summary>
    [Fact]
    public void RegionKeyboardEditsAreReversible()
    {
        using var harness = new FrameHarness(800, 300);
        var region = new TimelineRegion
        {
            Name = "Range",
            Range = new TimelineRange(new TimelineTime(1, 1),
            new TimelineTime(2, 1))
        };
        var history = new TimelineHistory(new TimelineDocument { Regions = [region] });
        var canvas = new TimelineCanvas { History = history, FrameRate = new TimelineFrameRate(30000, 1001) };
        void Draw(Gui gui) => canvas.Draw(gui, history.Document, id: "timeline");
        harness.Frame(Draw);
        harness.Frame(Draw);
        harness.Click(Draw, new Vector2(340, 30));
        harness.Input.PressKey(KeyboardKey.Right);
        harness.Frame(Draw);
        harness.Input.ReleaseKey(KeyboardKey.Right);
        harness.Frame(Draw);
        Assert.Equal(region.Range.Start + canvas.FrameRate.AtFrame(1), history.Document.Regions[0].Range.Start);
        harness.Input.PressKey(KeyboardKey.Delete);
        harness.Frame(Draw);
        harness.Input.ReleaseKey(KeyboardKey.Delete);
        Assert.Empty(history.Document.Regions);
        Assert.True(history.Undo());
        Assert.True(history.Undo());
        Assert.Equal(region, history.Document.Regions[0]);
    }
}
