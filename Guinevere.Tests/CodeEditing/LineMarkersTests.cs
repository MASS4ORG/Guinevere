namespace Guinevere.Tests.CodeEditing;

public sealed class LineMarkersTests
{
    static LineMarkers Marked(params int[] lines)
    {
        var markers = new LineMarkers();
        foreach (var line in lines)
        {
            markers.Add(line);
        }

        return markers;
    }

    static int[] Lines(LineMarkers markers) => [.. markers.All.Select(static marker => marker.Line)];

    [Fact]
    public void AddingANegativeLineThrows() =>
        Assert.Throws<ArgumentOutOfRangeException>(static () => new LineMarkers().Add(-1));

    [Fact]
    public void AddingMarksALineOnceAndKeepsTheFirstId()
    {
        var markers = new LineMarkers();

        var first = markers.Add(4);
        var again = markers.Add(4);

        Assert.Equal(first, again);
        Assert.Equal(1, markers.Count);
        Assert.True(markers.Contains(4));
        Assert.False(markers.Contains(3));
        Assert.True(markers.TryGet(4, out var found));
        Assert.Equal(first, found);
        Assert.False(markers.TryGet(3, out var missing));
        Assert.Equal(default, missing);
    }

    [Fact]
    public void RemovingReportsWhetherTheLineWasMarked()
    {
        var markers = Marked(2);

        Assert.True(markers.Remove(2));
        Assert.False(markers.Remove(2));
        Assert.Equal(0, markers.Count);
    }

    [Fact]
    public void TogglingFlipsTheLineAndGivesEachMarkerANewId()
    {
        var markers = new LineMarkers();

        Assert.True(markers.Toggle(1));
        var first = markers.Add(1).Id;
        Assert.False(markers.Toggle(1));
        Assert.True(markers.Toggle(1));

        Assert.NotEqual(first, markers.Add(1).Id);
    }

    [Fact]
    public void ClearRemovesEveryMarkerAndIsSilentWhenEmpty()
    {
        var markers = Marked(1, 5);
        var raised = 0;
        markers.Changed += () => raised++;

        markers.Clear();
        markers.Clear();

        Assert.Equal(0, markers.Count);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void AllIsSortedByLineAndCachedUntilTheSetChanges()
    {
        var markers = Marked(9, 2, 5);

        var all = markers.All;

        Assert.Equal([2, 5, 9], Lines(markers));
        Assert.Same(all, markers.All);
        markers.Add(1);
        Assert.NotSame(all, markers.All);
        Assert.Equal([1, 2, 5, 9], Lines(markers));
    }

    [Fact]
    public void ChangedIsRaisedOncePerUserChange()
    {
        var markers = new LineMarkers();
        var raised = 0;
        markers.Changed += () => raised++;

        markers.Add(1);
        markers.Add(1);
        Assert.Equal(1, raised);
        markers.Toggle(1);
        Assert.Equal(2, raised);
        markers.Toggle(1);
        Assert.Equal(3, raised);
        markers.Remove(1);
        Assert.Equal(4, raised);
        markers.Remove(1);
        Assert.Equal(4, raised);
    }

    [Fact]
    public void InsertingAboveMovesMarkersDownAndKeepsTheirIds()
    {
        var markers = Marked(3, 6);
        var ids = markers.All.Select(static marker => marker.Id).ToArray();
        var raised = 0;
        markers.Changed += () => raised++;

        markers.Shift(1, 2);

        Assert.Equal([5, 8], Lines(markers));
        Assert.Equal(ids, markers.All.Select(static marker => marker.Id));
        Assert.Equal(1, raised);
    }

    [Fact]
    public void InsertingAtOrBelowAMarkerLeavesItAndTouchesNothing()
    {
        var markers = Marked(2);
        var raised = 0;
        markers.Changed += () => raised++;

        markers.Shift(2, 3);
        markers.Shift(5, 3);
        markers.Shift(0, 0);

        Assert.Equal([2], Lines(markers));
        Assert.Equal(0, raised);
    }

    [Fact]
    public void DeletingLinesAboveMovesMarkersUp()
    {
        var markers = Marked(7);

        markers.Shift(2, -3);

        Assert.Equal([4], Lines(markers));
    }

    [Fact]
    public void DeletingCoveredLinesMovesTheMarkerToTheFirstLine()
    {
        var markers = Marked(1, 3, 4, 8);

        markers.Shift(2, -2);

        Assert.Equal([1, 2, 6], Lines(markers));
    }

    [Fact]
    public void MergingOntoAnExistingMarkerKeepsTheExistingId()
    {
        var markers = Marked(2, 3);
        var existing = markers.Add(2).Id;

        markers.Shift(2, -1);

        Assert.Single(markers.All);
        Assert.Equal(new LineMarker(existing, 2), markers.All[0]);
    }

    [Fact]
    public void MergingWithoutAnExistingMarkerKeepsTheMovedId()
    {
        var markers = Marked(3);
        var id = markers.Add(3).Id;

        markers.Shift(1, -2);

        Assert.Equal(new LineMarker(id, 1), markers.All[0]);
    }
}
