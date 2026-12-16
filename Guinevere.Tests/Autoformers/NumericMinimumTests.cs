using Autoformers;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public sealed class NumericMinimumTests
{
    [Fact]
    public void NullableFieldsClampByTheirUnderlyingType()
    {
        Assert.Equal(10, NumericMinimum.Clamp(3, typeof(int?), new MinValueAttribute(10), null));
    }

    [Fact]
    public void FloatingMinimumsRoundUpToTheNearestRepresentableValue()
    {
        // 1.0000000001 rounds down to 1f in single precision, so the clamped value steps up one ULP.
        var minimum = new MinValueAttribute(1.0000000001);
        var stepped = MathF.BitIncrement(1f);

        Assert.Equal(stepped, NumericMinimum.Clamp(0f, typeof(float), minimum, null));
        Assert.Equal(new Vector2(stepped, stepped), NumericMinimum.Clamp(Vector2.Zero, typeof(Vector2), minimum, null));
    }

    [Fact]
    public void NotANumberClampsToTheMinimum()
    {
        var minimum = new MinValueAttribute(0.5);

        Assert.Equal(0.5f, NumericMinimum.Clamp(float.NaN, typeof(float), minimum, null));
        Assert.Equal(0.5d, NumericMinimum.Clamp(double.NaN, typeof(double), minimum, null));
        Assert.Equal(new Vector2(0.5f, 3f), NumericMinimum.Clamp(new Vector2(float.NaN, 3f), typeof(Vector2), minimum, null));
    }

    [Fact]
    public void MinimumsBelowTheTypeRangeKeepTheValue()
    {
        var minimum = new MinValueAttribute(-1e100);

        Assert.Equal(-5, NumericMinimum.Clamp(-5, typeof(int), minimum, null));
        Assert.Equal(-5m, NumericMinimum.Clamp(-5m, typeof(decimal), minimum, null));
    }

    [Fact]
    public void ImpossibleIntegralMinimumThrowsInsteadOfWrapping()
    {
        Assert.Throws<InvalidOperationException>(static () =>
            NumericMinimum.Clamp(5, typeof(int), new MinValueAttribute(3e9), null));
    }

    [Fact]
    public void MaximumClampsFloatingAndVectorValuesWithinTheirRepresentableBound()
    {
        // 0.1 rounds up in single precision, so the bound steps down one ULP.
        var bound = MathF.BitDecrement(0.1f);
        var maximum = new MaxValueAttribute(0.1);

        Assert.Equal(0.1d, NumericMinimum.ClampMaximum(double.PositiveInfinity, typeof(double), maximum, null));
        Assert.Equal(0.1d, NumericMinimum.ClampMaximum(double.NaN, typeof(double), maximum, null));
        Assert.Equal(bound, NumericMinimum.ClampMaximum(5f, typeof(float), maximum, null));
        Assert.Equal(bound, NumericMinimum.ClampMaximum(float.NaN, typeof(float), maximum, null));
        Assert.Equal(new Vector2(bound, 0.05f),
            NumericMinimum.ClampMaximum(new Vector2(5, 0.05f), typeof(Vector2), maximum, null));
        Assert.Equal(new Vector2(bound, bound),
            NumericMinimum.ClampMaximum(new Vector2(float.NaN, 5), typeof(Vector2), maximum, null));
    }

    [Fact]
    public void MaximumClampsDecimalsAndRejectsImpossibleIntegers()
    {
        Assert.Equal(10m, NumericMinimum.ClampMaximum(99m, typeof(decimal), new MaxValueAttribute(10), null));
        Assert.Throws<InvalidOperationException>(static () =>
            NumericMinimum.ClampMaximum(5, typeof(int), new MaxValueAttribute(-3e9), null));
    }

    [Fact]
    public void UnsupportedNumericTypesAreRejectedByBothDirections()
    {
        Assert.Throws<InvalidOperationException>(static () =>
            NumericMinimum.Clamp("text", typeof(string), new MinValueAttribute(0), null));
        Assert.Throws<InvalidOperationException>(static () =>
            NumericMinimum.ClampMaximum("text", typeof(string), new MaxValueAttribute(1), null));
    }
}
