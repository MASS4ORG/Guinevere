using Autoformers;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public sealed class MinValueTests
{
    [Fact]
    public void VectorBoundsClampEachComponent()
    {
        var target = new VectorBoundsModel();
        var field = FormField.ForMember(typeof(VectorBoundsModel).GetProperty(nameof(VectorBoundsModel.Value))!, target);

        Assert.True(field.SetValue(new Vector3(-2, 5, 20)));
        Assert.Equal(new Vector3(0, 5, 10), target.Value);
    }

    sealed class VectorBoundsModel
    {
        [MinValue(0), MaxValue(10)] public Vector3 Value { get; set; }
    }
    [Fact]
    public void MinimumClampsEverySupportedNumericFieldType()
    {
        var model = new NumericModel();

        AssertClamps(model, nameof(NumericModel.Byte), (byte)1, (byte)5);
        AssertClamps(model, nameof(NumericModel.SByte), (sbyte)-5, (sbyte)-2);
        AssertClamps(model, nameof(NumericModel.Short), (short)1, (short)4);
        AssertClamps(model, nameof(NumericModel.UShort), (ushort)1, (ushort)5);
        AssertClamps(model, nameof(NumericModel.Int), -5, 10);
        AssertClamps(model, nameof(NumericModel.UInt), 1u, 10u);
        AssertClamps(model, nameof(NumericModel.Long), 1L, 10L);
        AssertClamps(model, nameof(NumericModel.ULong), 1UL, 10UL);
        AssertClamps(model, nameof(NumericModel.Float), 0.1f, 0.5f);
        AssertClamps(model, nameof(NumericModel.Double), 0.1d, 0.5d);
        AssertClamps(model, nameof(NumericModel.Decimal), 0.1m, 0.5m);
    }

    [Fact]
    public void MaximumClampsNumericValuesAndCombinesWithMinimum()
    {
        var model = new MaximumModel();
        var field = FormField.ForMember(typeof(MaximumModel).GetProperty(nameof(MaximumModel.Value))!, model);
        Assert.True(field.SetValue(99));
        Assert.Equal(10, model.Value);
        Assert.Equal(10d, field.Maximum);
        Assert.Equal(10d, BuiltinDrawers.NumberBounds(field).Max);
    }

    [Fact]
    public void MaximumClampsSignedUnsignedFloatingAndDecimalEdges()
    {
        var model = new MaximumEdgesModel();

        Assert.True(Field(model, nameof(MaximumEdgesModel.Signed)).SetValue(long.MaxValue));
        Assert.Equal(long.MaxValue, model.Signed);
        Assert.True(Field(model, nameof(MaximumEdgesModel.Unsigned)).SetValue(ulong.MaxValue));
        Assert.Equal(ulong.MaxValue, model.Unsigned);
        Assert.True(Field(model, nameof(MaximumEdgesModel.Fractional)).SetValue(4.9));
        Assert.Equal(4, model.Fractional);
        Assert.True(Field(model, nameof(MaximumEdgesModel.Float)).SetValue(float.PositiveInfinity));
        Assert.Equal(float.MaxValue, model.Float);
        Assert.True(Field(model, nameof(MaximumEdgesModel.Double)).SetValue(double.PositiveInfinity));
        Assert.Equal(double.MaxValue, model.Double);
        Assert.True(Field(model, nameof(MaximumEdgesModel.Decimal)).SetValue(decimal.MaxValue));
        Assert.Equal(decimal.MaxValue, model.Decimal);
        Assert.True(Field(model, nameof(MaximumEdgesModel.Nullable)).SetValue(9));
        Assert.Equal(3, model.Nullable);
    }

    [Fact]
    public void MaximumCombinesRangeAndPreservesExactAndFloatingLimits()
    {
        var model = new MaximumRangeModel();

        Assert.True(Field(model, nameof(MaximumRangeModel.Ranged)).SetValue(99));
        Assert.Equal(7, model.Ranged);
        Assert.True(Field(model, nameof(MaximumRangeModel.Fractional)).SetValue(99));
        Assert.Equal(4, model.Fractional);
        Assert.True(Field(model, nameof(MaximumRangeModel.ExactLong)).SetValue(long.MaxValue));
        Assert.Equal(long.MaxValue - 1, model.ExactLong);
        Assert.True(Field(model, nameof(MaximumRangeModel.Decimal)).SetValue(decimal.MaxValue));
        Assert.Equal(decimal.MaxValue, model.Decimal);
        Assert.True(Field(model, nameof(MaximumRangeModel.Float)).SetValue(float.PositiveInfinity));
        Assert.Equal(0.1f, model.Float);

        var incompatible = Field(model, nameof(MaximumRangeModel.NoInteger));
        Assert.True(incompatible.IsReadOnly);
        Assert.True(Field(model, nameof(MaximumRangeModel.FloatBelowMinimum)).IsReadOnly);
        Assert.True(Field(model, nameof(MaximumRangeModel.DecimalBelowMinimum)).IsReadOnly);
        Assert.True(Field(model, nameof(MaximumRangeModel.IntBelowMinimum)).IsReadOnly);
        Assert.True(Field(model, nameof(MaximumRangeModel.Text)).IsReadOnly);
        Assert.True(Field(model, nameof(MaximumRangeModel.FloatExactLimit)).SetValue(float.PositiveInfinity));
        Assert.Equal(MathF.BitDecrement(0.1f), model.FloatExactLimit);
    }

    [Fact]
    public void IntegralMinimumKeepsExactLongPrecisionAndCombinesWithRange()
    {
        var model = new NumericModel();
        var exact = Field(model, nameof(NumericModel.ExactLong));
        var ranged = Field(model, nameof(NumericModel.Ranged));

        Assert.True(exact.SetValue(long.MaxValue - 1));
        Assert.Equal(long.MaxValue, model.ExactLong);
        Assert.True(Field(model, nameof(NumericModel.RangedExactLong)).SetValue(0L));
        Assert.Equal(long.MaxValue, model.RangedExactLong);
        var exactUnsigned = Field(model, nameof(NumericModel.ExactULong));
        Assert.True(exactUnsigned.SetValue(ulong.MaxValue - 1));
        Assert.Equal(ulong.MaxValue, model.ExactULong);
        Assert.Equal((2d, 20d), BuiltinDrawers.NumberBounds(ranged));
        Assert.True(ranged.SetValue(-20));
        Assert.Equal(2, model.Ranged);
        Assert.True(Field(model, nameof(NumericModel.RangeFloor)).SetValue(0));
        Assert.Equal(5, model.RangeFloor);
        Assert.True(Field(model, nameof(NumericModel.Fractional)).SetValue(0));
        Assert.Equal(3, model.Fractional);
    }

    [Fact]
    public void CombinedFieldsClampPerOwnerAndKeepReadOnlyPolicy()
    {
        var first = new NumericModel();
        var second = new NumericModel();
        var shared = FormField.Combine([Field(first, nameof(NumericModel.Int)), Field(second, nameof(NumericModel.Int))]);

        Assert.True(shared.SetValue(2));
        Assert.Equal(10, first.Int);
        Assert.Equal(10, second.Int);

        var locked = FormField.Combine([Field(first, nameof(NumericModel.Int)),
            Field(second, nameof(NumericModel.Int), new FormOptions { ReadOnly = true })]);
        Assert.True(locked.IsReadOnly);
        Assert.False(locked.SetValue(20));
        Assert.Equal(10, first.Int);
        Assert.Equal(10, second.Int);
    }

    [Fact]
    public void ConvertibleBoxedNumericWritesAreClamped()
    {
        var model = new NumericModel();
        var field = Field(model, nameof(NumericModel.Int));

        Assert.True(field.SetValue((short)2));
        Assert.Equal(10, model.Int);
    }

    [Fact]
    public void NullableNullUsesExistingNullPolicy()
    {
        var model = new NumericModel { Optional = 1 };
        var optional = Field(model, nameof(NumericModel.Optional));
        var rejecting = Field(model, nameof(NumericModel.Optional), new FormOptions { AcceptsNull = static _ => false });

        Assert.True(optional.SetValue(null));
        Assert.Null(model.Optional);
        Assert.False(rejecting.SetValue(null));
        Assert.True(optional.SetValue(1));
        Assert.Equal(4, model.Optional);
    }

    [Fact]
    public void NonNumericUseReportsFailureAndRefusesWrites()
    {
        List<FormFailure> failures = [];
        var model = new NumericModel();
        var field = Field(model, nameof(NumericModel.Text), new FormOptions { FailureReporter = failures.Add });

        Assert.True(field.IsReadOnly);
        Assert.False(field.SetValue("changed"));
        Assert.Equal("original", model.Text);
        Assert.Equal(FormFailureKind.Validation, Assert.Single(failures).Kind);
    }

    [Fact]
    public void UnrepresentableBoundsFailClosedAndReportInsteadOfCasting()
    {
        List<FormFailure> failures = [];
        var model = new NumericModel();
        var options = new FormOptions { FailureReporter = failures.Add };
        var tooLarge = Field(model, nameof(NumericModel.UnrepresentableLong), options);
        var decimalOverflow = Field(model, nameof(NumericModel.OutOfRangeDecimal), options);
        var rangeConflict = Field(model, nameof(NumericModel.ConflictingRange), options);
        var noInteger = Field(model, nameof(NumericModel.NoIntegerInRange), options);
        var floatOverflow = Field(model, nameof(NumericModel.UnrepresentableFloat), options);

        Assert.True(tooLarge.IsReadOnly);
        Assert.True(decimalOverflow.IsReadOnly);
        Assert.True(rangeConflict.IsReadOnly);
        Assert.True(noInteger.IsReadOnly);
        Assert.True(floatOverflow.IsReadOnly);
        Assert.False(tooLarge.SetValue(0L));
        Assert.False(decimalOverflow.SetValue(0m));
        Assert.False(rangeConflict.SetValue(0));
        Assert.False(noInteger.SetValue(0));
        Assert.False(floatOverflow.SetValue(0f));
        Assert.Equal(5, failures.Count(static failure => failure.Kind == FormFailureKind.Validation));
    }

    static void AssertClamps<T>(NumericModel model, string name, T input, T expected)
    {
        var field = Field(model, name);
        Assert.True(field.SetValue(input));
        Assert.Equal(expected, field.GetValue());
    }

    static FormField Field(NumericModel model, string name, FormOptions? options = null) =>
        FormField.ForMember(typeof(NumericModel).GetProperty(name)!, model, options);

    static FormField Field(MaximumEdgesModel model, string name, FormOptions? options = null) =>
        FormField.ForMember(typeof(MaximumEdgesModel).GetProperty(name)!, model, options);

    static FormField Field(MaximumRangeModel model, string name, FormOptions? options = null) =>
        FormField.ForMember(typeof(MaximumRangeModel).GetProperty(name)!, model, options);

    sealed class NumericModel
    {
        [MinValue(5)] public byte Byte { get; set; }
        [MinValue(-2)] public sbyte SByte { get; set; }
        [MinValue(4)] public short Short { get; set; }
        [MinValue(5)] public ushort UShort { get; set; }
        [MinValue(10)] public int Int { get; set; }
        [MinValue(10)] public uint UInt { get; set; }
        [MinValue(10)] public long Long { get; set; }
        [MinValue(10)] public ulong ULong { get; set; }
        [MinValue(0.5)] public float Float { get; set; }
        [MinValue(0.5)] public double Double { get; set; }
        [MinValue(0.5)] public decimal Decimal { get; set; }
        [MinValue(long.MaxValue)] public long ExactLong { get; set; }
        [Range(0, float.MaxValue), MinValue(long.MaxValue)] public long RangedExactLong { get; set; }
        [MinValue(ulong.MaxValue)] public ulong ExactULong { get; set; }
        [MinValue(4)] public int? Optional { get; set; }
        [Range(0, 20), MinValue(2)] public int Ranged { get; set; }
        [Range(5, 20), MinValue(2)] public int RangeFloor { get; set; }
        [MinValue(2.5)] public int Fractional { get; set; }
        [MinValue(ulong.MaxValue)] public long UnrepresentableLong { get; set; }
        [MinValue(double.MaxValue)] public decimal OutOfRangeDecimal { get; set; }
        [Range(0, 10), MinValue(11)] public int ConflictingRange { get; set; }
        [Range(0, 0.75f), MinValue(0.5)] public int NoIntegerInRange { get; set; }
        [MinValue(double.MaxValue)] public float UnrepresentableFloat { get; set; }
        [MinValue(0)] public string Text { get; set; } = "original";
    }

    sealed class MaximumModel { [MaxValue(10)] public int Value { get; set; } }

    sealed class MaximumEdgesModel
    {
        [MaxValue(long.MaxValue)] public long Signed { get; set; }
        [MaxValue(ulong.MaxValue)] public ulong Unsigned { get; set; }
        [MaxValue(4.5)] public int Fractional { get; set; }
        [MaxValue(float.MaxValue)] public float Float { get; set; }
        [MaxValue(double.MaxValue)] public double Double { get; set; }
        [MaxValue(double.MaxValue)] public decimal Decimal { get; set; }
        [MaxValue(3)] public int? Nullable { get; set; }
    }

    sealed class MaximumRangeModel
    {
        [Range(0, 7), MaxValue(10)] public int Ranged { get; set; }
        [MaxValue(4.9)] public int Fractional { get; set; }
        [MaxValue(long.MaxValue - 1)] public long ExactLong { get; set; }
        [MaxValue(double.MaxValue)] public decimal Decimal { get; set; }
        [Range(-1, 0.1f), MaxValue(10)] public float Float { get; set; }
        [Range(5.1f, 6), MaxValue(5.9)] public int NoInteger { get; set; }
        [MaxValue(-double.MaxValue)] public float FloatBelowMinimum { get; set; }
        [MaxValue(-1e100)] public decimal DecimalBelowMinimum { get; set; }
        [MaxValue((double)int.MinValue - 1)] public int IntBelowMinimum { get; set; }
        [MaxValue(1)] public string Text { get; set; } = "value";
        [MaxValue(0.1)] public float FloatExactLimit { get; set; }
    }
}
