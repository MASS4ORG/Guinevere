using Autoformers;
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

    sealed class Model
    {
        public double Progress { get; set; }
        public string Name { get; set; } = "progress";
    }
}
