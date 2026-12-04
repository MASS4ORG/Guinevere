namespace Guinevere.Tests;

/// <summary>Checks component-wise vector comparisons.</summary>
public class ImMathTests
{
    /// <summary>Every component contributes to four-dimensional equality.</summary>
    [Fact]
    public void ApproximatelyEqualsChecksEveryComponent()
    {
        var value = new Vector4(1, 2, 3, 4);
        Assert.True(ImMath.ApproximatelyEquals(value, value));
        Assert.False(ImMath.ApproximatelyEquals(value, value + Vector4.UnitX));
        Assert.False(ImMath.ApproximatelyEquals(value, value + Vector4.UnitY));
        Assert.False(ImMath.ApproximatelyEquals(value, value + Vector4.UnitZ));
        Assert.False(ImMath.ApproximatelyEquals(value, value + Vector4.UnitW));
    }
}
