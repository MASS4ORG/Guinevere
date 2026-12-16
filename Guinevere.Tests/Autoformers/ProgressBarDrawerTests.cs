using Autoformers;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class ProgressBarDrawerTests
{
    [Fact]
    public void FractionScalesNumericValuesToBounds()
    {
        var target = new Model { Progress = 50 };
        var field = FormField.ForMember(typeof(Model).GetProperty(nameof(Model.Progress))!, target);

        Assert.Equal(0.5f, ProgressBarDrawer.Fraction(field, new ProgressBarAttribute(0, 100)));
    }

    [Fact]
    public void UnsupportedValueReportsPresentationFailureAndUsesIndeterminateBar()
    {
        var target = new Model();
        var failures = new List<FormFailure>();
        var field = FormField.ForMember(typeof(Model).GetProperty(nameof(Model.Name))!, target,
            new FormOptions { FailureReporter = failures.Add });

        Assert.Null(ProgressBarDrawer.Fraction(field, new ProgressBarAttribute()));

        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Presentation, failure.Kind);
        Assert.Equal(nameof(Model.Name), failure.Member);
        Assert.IsType<InvalidOperationException>(failure.Exception);
    }

    [Fact]
    public void NonFiniteValueReportsPresentationFailure()
    {
        var target = new Model { Progress = double.PositiveInfinity };
        var failures = new List<FormFailure>();
        var field = FormField.ForMember(typeof(Model).GetProperty(nameof(Model.Progress))!, target,
            new FormOptions { FailureReporter = failures.Add });

        Assert.Null(ProgressBarDrawer.Fraction(field, new ProgressBarAttribute()));
        Assert.Equal(FormFailureKind.Presentation, Assert.Single(failures).Kind);
    }

    [Fact]
    public void DynamicBoundsUseOwnerMethodsAndReportInvalidValues()
    {
        var target = new Model { Progress = 50 };
        var failures = new List<FormFailure>();
        var field = FormField.ForMember(typeof(Model).GetProperty(nameof(Model.Progress))!, target,
            new FormOptions { FailureReporter = failures.Add });

        Assert.Equal(0.5f, ProgressBarDrawer.Fraction(field, new ProgressBarAttribute(nameof(Model.Low), nameof(Model.High))));
        target.LowValue = double.NaN;
        Assert.Null(ProgressBarDrawer.Fraction(field, new ProgressBarAttribute(nameof(Model.Low), nameof(Model.High))));
        Assert.NotEmpty(failures);
    }

    [Fact]
    public void UnresolvedBoundGettersReportPresentationFailuresAndDrawIndeterminate()
    {
        var target = new Model { Progress = 50 };
        var failures = new List<FormFailure>();
        var field = FormField.ForMember(typeof(Model).GetProperty(nameof(Model.Progress))!, target,
            new FormOptions { FailureReporter = failures.Add });

        Assert.Null(ProgressBarDrawer.Fraction(field, new ProgressBarAttribute("Missing", 100)));
        Assert.Contains(failures, static failure => failure.Exception.Message.Contains("'Missing'", StringComparison.Ordinal));

        failures.Clear();
        Assert.Null(ProgressBarDrawer.Fraction(field, new ProgressBarAttribute(0, "Missing")));
        Assert.Contains(failures,
            static failure => failure.Exception.Message.Contains("'Missing'", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(10, 10)]
    [InlineData(100, 0)]
    [InlineData(0, float.PositiveInfinity)]
    public void NonIncreasingOrNonFiniteBoundsReportArgumentOutOfRange(float min, float max)
    {
        var failures = new List<FormFailure>();
        var field = FormField.ForMember(typeof(Model).GetProperty(nameof(Model.Progress))!, new Model { Progress = 5 },
            new FormOptions { FailureReporter = failures.Add });

        Assert.Null(ProgressBarDrawer.Fraction(field, new ProgressBarAttribute(min, max)));

        var failure = Assert.Single(failures);
        Assert.IsType<ArgumentOutOfRangeException>(failure.Exception);
        Assert.Equal(FormFailureKind.Presentation, failure.Kind);
    }

    [Fact]
    public void FractionOutsideTheFloatRangeReportsArgumentOutOfRange()
    {
        var failures = new List<FormFailure>();
        var field = FormField.ForMember(typeof(Model).GetProperty(nameof(Model.Progress))!,
            new Model { Progress = 1e30 }, new FormOptions { FailureReporter = failures.Add });

        Assert.Null(ProgressBarDrawer.Fraction(field, new ProgressBarAttribute(0f, 1e-10f)));
        Assert.IsType<ArgumentOutOfRangeException>(Assert.Single(failures).Exception);
    }

    [Fact]
    public void EmptyNullableValueIsIndeterminateWithoutAFailure()
    {
        var failures = new List<FormFailure>();
        var field = FormField.ForMember(typeof(NullableModel).GetProperty(nameof(NullableModel.Maybe))!,
            new NullableModel(), new FormOptions { FailureReporter = failures.Add });

        Assert.Null(ProgressBarDrawer.Fraction(field, new ProgressBarAttribute()));
        Assert.Empty(failures);
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class NullableModel
    {
        public double? Maybe { get; set; }
    }

    sealed class Model
    {
        public double Progress { get; set; }
        public double LowValue { get; set; }
        public double Low() => LowValue;
        public double High() => 100;
        public string Name { get; set; } = "progress";
    }
}
