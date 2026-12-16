using System.Reflection;
using Autoformers;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

/// <summary>Verifies how the built-in drawers resolve slider limits from members and report unusable ones.</summary>
public sealed class BuiltinDrawersTests
{
    [Fact]
    public void SliderLimitsReadTheMinimumAndMaximumOfARangeMember()
    {
        var failures = new List<FormFailure>();
        var field = Field(nameof(Model.Ranged), new Model(), failures);

        Assert.True(Bounds(field, out var min, out var max));
        Assert.Equal((1d, 9d), (min, max));
        Assert.Empty(failures);
    }

    [Fact]
    public void SliderLimitsReadTheComponentsOfAVectorMember()
    {
        var field = Field(nameof(Model.FromVector), new Model());

        Assert.True(Bounds(field, out var min, out var max));
        Assert.Equal((1d, 4d), (min, max));
    }

    [Fact]
    public void SliderLimitsReadSeparateEndpointMembers()
    {
        var field = Field(nameof(Model.Endpoints), new Model());

        Assert.True(Bounds(field, out var min, out var max));
        Assert.Equal((1d, 9d), (min, max));
    }

    [Fact]
    public void UnreadableEndpointMemberIsReportedAndRejected()
    {
        var failures = new List<FormFailure>();
        var field = Field(nameof(Model.Unresolved), new Model(), failures);

        Assert.False(Bounds(field, out _, out _));
        Assert.Equal(FormFailureKind.Presentation, Assert.Single(failures).Kind);
    }

    [Fact]
    public void InvertedSliderLimitsAreReportedAndRejected()
    {
        var failures = new List<FormFailure>();
        var field = Field(nameof(Model.Inverted), new Model(), failures);

        Assert.False(Bounds(field, out _, out _));
        Assert.Equal(FormFailureKind.Presentation, Assert.Single(failures).Kind);
    }

    [Fact]
    public void RangeBoundsWithoutAMemberAreUnresolvedWithoutAReport()
    {
        var failures = new List<FormFailure>();
        var field = Field(nameof(Model.Unbounded), new Model(), failures);

        Assert.False(Bounds(field, out _, out _));
        Assert.Empty(failures);
    }

    [Fact]
    public void UnconvertibleRangeBoundIsReportedAsAFormatFailure()
    {
        var failures = new List<FormFailure>();
        var field = Field(nameof(Model.Labelled), new Model(), failures);

        Assert.False(Bounds(field, out _, out _));
        Assert.IsType<FormatException>(Assert.Single(failures).Exception);
    }

    [Fact]
    public void ThrowingRangeBoundIsReportedAsATargetInvocationFailure()
    {
        var failures = new List<FormFailure>();
        var field = Field(nameof(Model.Throwing), new Model(), failures);

        Assert.False(Bounds(field, out _, out _));
        Assert.IsType<TargetInvocationException>(Assert.Single(failures).Exception);
    }

    static FormField Field(string member, object target, List<FormFailure>? failures = null) =>
        FormField.ForMember(target.GetType().GetProperty(member)!, target,
            new FormOptions { FailureReporter = failure => failures?.Add(failure) });

    static bool Bounds(FormField field, out double min, out double max) =>
        BuiltinDrawers.SliderBounds(field, field.Attribute<MinMaxSliderAttribute>()!, out min, out max);

    sealed class Model
    {
        [MinMaxSlider("Limits")]
        public NumericRange<float> Ranged { get; set; } = new(2f, 8f);

        public NumericRange<float> Limits => new(1f, 9f);

        [MinMaxSlider("Vector")]
        public NumericRange<float> FromVector { get; set; } = new(2f, 8f);

        public Vector2 Vector => new(1f, 4f);

        [MinMaxSlider("Low", "High")]
        public NumericRange<float> Endpoints { get; set; } = new(2f, 8f);

        public float Low => 1f;

        public float High => 9f;

        [MinMaxSlider("Missing", 9f)]
        public NumericRange<float> Unresolved { get; set; } = new(2f, 8f);

        [MinMaxSlider("InvertedLimits")]
        public NumericRange<float> Inverted { get; set; } = new(2f, 8f);

        public Vector2 InvertedLimits => new(5f, 2f);

        [MinMaxSlider("PlainLimits")]
        public NumericRange<float> Unbounded { get; set; } = new(2f, 8f);

        public PlainBounds PlainLimits => new();

        [MinMaxSlider("TextBounds")]
        public NumericRange<float> Labelled { get; set; } = new(2f, 8f);

        public TextBounds TextBounds => new();

        [MinMaxSlider("ThrowingBounds")]
        public NumericRange<float> Throwing { get; set; } = new(2f, 8f);

        public ThrowingBounds ThrowingBounds => new();
    }

    sealed class PlainBounds
    {
        public int Count { get; } = 0;
    }

    sealed class TextBounds
    {
        public string Minimum => "low";

        public string Maximum => "high";
    }

    sealed class ThrowingBounds
    {
        public double Minimum => throw new InvalidOperationException("Unavailable.");

        public double Maximum => 1d;
    }
}
