namespace Guinevere.Tests.Controls.Behavior;

/// <summary>Roving tab stop arithmetic for segmented controls and radio groups.</summary>
public class RovingFocusTests
{
    static readonly bool[] Mixed = [true, false, true, true];

    [Theory]
    [InlineData(0, 1, 2)]
    [InlineData(3, 1, 0)]
    [InlineData(0, -1, 3)]
    [InlineData(2, -1, 0)]
    [InlineData(-1, 1, 0)]
    public void NextEnabledSkipsDisabledItemsAndWraps(int from, int step, int expected)
    {
        Assert.Equal(expected, RovingFocus.NextEnabled(Mixed, from, step));
    }

    [Fact]
    public void NextEnabledIsMinusOneWhenNothingIsEnabledOrThereAreNoItems()
    {
        Assert.Equal(-1, RovingFocus.NextEnabled([false, false], 0, 1));
        Assert.Equal(-1, RovingFocus.NextEnabled([], 0, 1));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 3)]
    public void EdgeEnabledFindsTheFirstOrLastEnabledItem(bool last, int expected)
    {
        Assert.Equal(expected, RovingFocus.EdgeEnabled(Mixed, last));
        Assert.Equal(-1, RovingFocus.EdgeEnabled([false], last));
    }

    [Theory]
    [InlineData(KeyboardKey.Left, false, -1)]
    [InlineData(KeyboardKey.Right, false, 1)]
    [InlineData(KeyboardKey.Up, false, 0)]
    [InlineData(KeyboardKey.Down, false, 0)]
    [InlineData(KeyboardKey.Up, true, -1)]
    [InlineData(KeyboardKey.Down, true, 1)]
    [InlineData(KeyboardKey.Left, true, 0)]
    [InlineData(KeyboardKey.Enter, true, 0)]
    public void AxisStepFollowsTheGroupsOrientation(KeyboardKey key, bool vertical, int expected)
    {
        Assert.Equal(expected, RovingFocus.AxisStep(key, vertical));
    }

    [Theory]
    [InlineData(KeyboardKey.Right, false, 0, 2)]
    [InlineData(KeyboardKey.Left, false, 0, 3)]
    [InlineData(KeyboardKey.Down, true, 3, 0)]
    [InlineData(KeyboardKey.Home, false, 2, 0)]
    [InlineData(KeyboardKey.End, true, 0, 3)]
    [InlineData(KeyboardKey.Down, false, 0, -1)]
    [InlineData(KeyboardKey.A, false, 0, -1)]
    public void TargetForMovesAlongTheAxisAndToTheEdges(KeyboardKey key, bool vertical, int active, int expected)
    {
        Assert.Equal(expected, RovingFocus.TargetFor(key, vertical, Mixed, active));
    }
}
