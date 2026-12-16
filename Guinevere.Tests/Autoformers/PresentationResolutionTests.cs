using Autoformers;
using Guinevere.Tests.Mocks;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class PresentationResolutionTests
{
    [Fact]
    public void MissingMemberIsReportedAndShownAsWritten()
    {
        var failures = new List<FormFailure>();
        var field = FieldOf(new Probe(), nameof(Probe.Value), failures);

        Assert.Equal("$Nope", PresentationMember.Text(field, "$Nope"));
        Assert.Contains("'Nope' was not found on 'Probe'", Assert.Single(failures).Exception.Message);
    }

    [Fact]
    public void HiddenPropertyResolvesToTheMostDerivedMember()
    {
        var failures = new List<FormFailure>();
        var field = FieldOf(new Probe(), nameof(Probe.Value), failures);

        Assert.Equal("derived", PresentationMember.Text(field, "$Tag"));
        Assert.Empty(failures);
    }

    [Fact]
    public void MethodWithParametersIsReportedAsUnsupported()
    {
        var failures = new List<FormFailure>();
        var field = FieldOf(new Probe(), nameof(Probe.Value), failures);

        Assert.Equal("$Format", PresentationMember.Text(field, "$Format"));
        Assert.Contains("parameterless method", Assert.Single(failures).Exception.Message);
    }

    [Fact]
    public void ThrowingMemberReportsTheInnerException()
    {
        var failures = new List<FormFailure>();
        var field = FieldOf(new Probe(), nameof(Probe.Value), failures);

        Assert.Equal("$Boom", PresentationMember.Text(field, "$Boom"));
        var exception = Assert.Single(failures).Exception;
        Assert.IsType<InvalidOperationException>(exception);
        Assert.Equal("boom", exception.Message);
    }

    [Fact]
    public void NullValueShowsNothingWithoutAFailure()
    {
        var failures = new List<FormFailure>();
        var field = FieldOf(new Probe(), nameof(Probe.Value), failures);

        Assert.Equal(string.Empty, PresentationMember.Text(field, "$Maybe"));
        Assert.Empty(failures);
    }

    [Fact]
    public void VisibilityReferenceMustBeABoolean()
    {
        var failures = new List<FormFailure>();
        var field = FieldOf(new Probe(), nameof(Probe.Value), failures);

        Assert.False(PresentationMember.Flag(field, nameof(Probe.Caption)));
        Assert.Contains("must return a bool, not String", Assert.Single(failures).Exception.Message);
    }

    [Fact]
    public void PresentationReadsThePrimaryOwnerOfACombinedField()
    {
        var first = new Probe { Caption = "first" };
        var second = new Probe { Caption = "second" };
        var combined = FormField.Combine([FieldOf(first, nameof(Probe.Value)), FieldOf(second, nameof(Probe.Value))]);

        Assert.Equal(2, combined.Sources.Count);
        Assert.Equal("first", PresentationMember.Text(combined, "$Caption"));
    }

    [Fact]
    public void SliderBoundsMustBeFiniteAndIncreasingAndSaySo()
    {
        var failures = new List<FormFailure>();
        var probe = new Probe { Low = 5, High = 5 };
        var field = FieldOf(probe, nameof(Probe.Value), failures);

        var slider = new MinMaxSliderAttribute(nameof(Probe.Low), nameof(Probe.High));

        Assert.False(BuiltinDrawers.SliderBounds(field, slider, out _, out _));
        Assert.Contains("finite and increasing", Assert.Single(failures).Exception.Message);
    }

    [Fact]
    public void NonFiniteSliderLimitIsReported()
    {
        var failures = new List<FormFailure>();
        var field = FieldOf(new Probe(), nameof(Probe.Value), failures);

        Assert.False(BuiltinDrawers.SliderBounds(field,
            new MinMaxSliderAttribute(nameof(Probe.Low), nameof(Probe.Infinite)), out _, out _));
        Assert.Contains("must be a finite number", Assert.Single(failures).Exception.Message);
    }

    [Fact]
    public void ProgressBoundsMayBeParameterlessOwnerMethods()
    {
        var probe = new Probe { Value = 40 };
        var field = FieldOf(probe, nameof(Probe.Value));

        Assert.Equal(0.5f, ProgressBarDrawer.Fraction(field,
            new ProgressBarAttribute(nameof(Probe.GetLow), nameof(Probe.High))));
    }

    [Fact]
    public void PresentedValueIsTakenOnceAcrossBothPasses()
    {
        var context = new FormRenderContext();
        var calls = 0;

        Assert.Equal("kg", context.Presented("unit", Pass.Pass1Build, () => { calls++; return "kg"; }));
        Assert.Equal("kg", context.Presented("unit", Pass.Pass2Render, () => { calls++; return "lb"; }));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void PresentedValueIsReadAgainOnTheNextFrame()
    {
        using var harness = new FrameHarness(700, 300);
        var model = new Labelled();
        var field = FieldOf(model, nameof(Labelled.Value));
        var context = new FormRenderContext();

        harness.Frame(gui => gui.FormField(field, "value", context));
        Assert.Equal("First", field.Label);
        model.Caption = "Second";
        harness.Frame(gui => gui.FormField(field, "value", context));

        Assert.Equal("Second", field.Label);
    }

    [Fact]
    public void UnresolvedLabelIsReportedOncePerFrame()
    {
        using var harness = new FrameHarness(700, 300);
        var failures = new List<FormFailure>();
        var field = FieldOf(new Labelled(), nameof(Labelled.Other), failures);
        var context = new FormRenderContext();

        harness.Frame(gui => gui.FormField(field, "other", context));

        Assert.Single(failures);
        Assert.Equal("$Nope", field.Label);
    }

    [Fact]
    public void SuffixNodeIsNotAddedInPassTwoWhenTheOwnerChangesMidFrame()
    {
        using var harness = new FrameHarness(700, 300);
        var model = new Labelled { Unit = string.Empty };
        var field = FieldOf(model, nameof(Labelled.Value));
        var context = new FormRenderContext();

        harness.Frame(gui =>
        {
            if (gui.Pass == Pass.Pass2Render)
            {
                model.Unit = "kg";
            }

            gui.FormField(field, "value", context);
        });

        // A node first built in the render pass was never laid out, so it would shift the row.
        Assert.Null(Find(harness.Gui.RootNode!, "value/suffix"));
    }

    [Fact]
    public void SliderEditorIsNotSwappedInPassTwoWhenItsLimitsChangeMidFrame()
    {
        using var harness = new FrameHarness(700, 300);
        var model = new Ranged { High = 10 };
        var field = FieldOf(model, nameof(Ranged.Interval));
        var context = new FormRenderContext();

        harness.Frame(gui =>
        {
            if (gui.Pass == Pass.Pass2Render)
            {
                model.High = 60;
            }

            gui.FormField(field, "interval", context);
        });

        Assert.Null(Find(harness.Gui.RootNode!, "interval/minimum"));
    }

    static FormField FieldOf(object owner, string member) => FieldOf(owner, member, []);

    static FormField FieldOf(object owner, string member, List<FormFailure> failures) =>
        FormField.ForMember(owner.GetType().GetProperty(member)!, owner,
            new FormOptions { FailureReporter = failures.Add });

    static LayoutNode? Find(LayoutNode node, string id) => node.Id == id ? node
        : node.Children.Select(child => Find(child, id)).FirstOrDefault(static child => child is not null);

    class ShadowBase
    {
        public string Tag => "base";
    }

    sealed class Probe : ShadowBase
    {
        public string Caption { get; set; } = "first";
        public int Value { get; set; } = 1;
        public double Low { get; set; } = 20;
        public double High { get; set; } = 60;
        public double Infinite => double.PositiveInfinity;
        public new string Tag => "derived";
        public string? Maybe => null;
        public string Format(int digits) => digits.ToString(System.Globalization.CultureInfo.InvariantCulture);
        public string Boom() => throw new InvalidOperationException("boom");
        public double GetLow() => Low;
    }

    sealed class Labelled
    {
        public string Caption { get; set; } = "First";
        public string Unit { get; set; } = "kg";
        [LabelText("$Caption"), SuffixLabel("$Unit", overlay: true)] public int Value { get; set; }
        [LabelText("$Nope")] public int Other { get; set; }
    }

    sealed class Ranged
    {
        public int Low { get; set; } = 20;
        public int High { get; set; } = 60;
        [MinMaxSlider(nameof(Low), nameof(High))] public NumericRange<int> Interval { get; set; } = new(20, 60);
    }
}
