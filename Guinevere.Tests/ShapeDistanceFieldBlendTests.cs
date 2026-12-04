namespace Guinevere.Tests;

public class ShapeDistanceFieldBlendTests
{
    [Fact]
    public void DiagonalSquaresKeepTheirCornersSeparate()
    {
        // Two squares meeting at one corner form a saddle cell, which needs the four-crossing link.
        var builder = new SKPathBuilder();
        builder.AddRect(new SKRect(0, 0, 6, 6));
        builder.AddRect(new SKRect(6, 6, 20, 20));

        var blended = ShapeDistanceField.Blend(builder.Detach(), new SKPath(), 0);

        Assert.True(blended.Contains(3, 3));
        Assert.True(blended.Contains(13, 13));
        Assert.False(blended.Contains(3, 13));
        Assert.False(blended.Contains(13, 3));
    }
}
