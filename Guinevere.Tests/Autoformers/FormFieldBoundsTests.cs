using Autoformers;
using Guinevere.Tests.Mocks;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public sealed class FormFieldBoundsTests
{
    [Fact]
    public void BoundsFollowFieldPropertyMethodAndStaticMembers()
    {
        var target = new Model { Low = 2, Cap = 8 };
        Model.StaticCap = 6;

        Assert.True(Field(target, nameof(Model.ByFieldAndProperty)).SetValue(1));
        Assert.Equal(2, target.ByFieldAndProperty);
        Assert.True(Field(target, nameof(Model.ByFieldAndProperty)).SetValue(50));
        Assert.Equal(8, target.ByFieldAndProperty);

        Assert.True(Field(target, nameof(Model.ByMethod)).SetValue(50));
        Assert.Equal(16, target.ByMethod);
        Assert.True(Field(target, nameof(Model.ByStatic)).SetValue(50));
        Assert.Equal(6, target.ByStatic);

        target.Cap = 3;
        var field = Field(target, nameof(Model.ByFieldAndProperty));
        Assert.Equal(3d, field.Maximum);
        Assert.Equal(2d, field.Minimum);
        Assert.True(field.SetValue(50));
        Assert.Equal(3, target.ByFieldAndProperty);
    }

    [Fact]
    public void ExactIntegralBoundsKeepTheirDigits()
    {
        var target = new Model { BigCap = long.MaxValue - 1 };

        Assert.True(Field(target, nameof(Model.Big)).SetValue(long.MaxValue));
        Assert.Equal(long.MaxValue - 1, target.Big);
    }

    [Fact]
    public void UnreadableBoundIsReportedAndRefusesWrites()
    {
        List<FormFailure> failures = [];
        var target = new Model();
        var options = new FormOptions { FailureReporter = failures.Add };

        Assert.False(Field(target, nameof(Model.Missing), options).SetValue(3));
        Assert.False(Field(target, nameof(Model.NotANumber), options).SetValue(3));
        Assert.False(Field(target, nameof(Model.Throws), options).SetValue(3));
        Assert.False(Field(target, nameof(Model.CrossedOver), options).SetValue(3));

        Assert.All(failures, static failure => Assert.NotNull(failure.Exception));
        Assert.True(failures.Count >= 4);
        Assert.Equal(0, target.Missing);
    }

    [Fact]
    public void SharedFieldClampsEachOwnerToItsOwnBound()
    {
        var small = new Model { Cap = 5 };
        var large = new Model { Cap = 50 };
        var field = FormField.Combine([Field(small, nameof(Model.ByFieldAndProperty)),
            Field(large, nameof(Model.ByFieldAndProperty))]);

        Assert.Equal(5d, field.Maximum);
        Assert.True(field.SetValue(20));

        Assert.Equal(5, small.ByFieldAndProperty);
        Assert.Equal(20, large.ByFieldAndProperty);
    }

    [Fact]
    public void BoundsAreReadOncePerFrameForBothPasses()
    {
        var target = new Model();
        var field = Field(target, nameof(Model.Counted));
        var context = new FormRenderContext();
        using var harness = new FrameHarness(800, 500);

        harness.Frame(gui =>
        {
            using (gui.Node(-1, -1, "root").ExpandWidth().Direction(Axis.Vertical).Enter())
            {
                gui.FormField(field, "field", context);
            }
        });

        Assert.Equal(1, target.CountedReads);
    }



    static FormField Field(Model target, string name, FormOptions? options = null) =>
        FormField.ForMember(typeof(Model).GetProperty(name)!, target, options);

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Model
    {
        public static int StaticCap;
        public int Low = 0;
        public int Cap { get; set; } = 10;
        public long BigCap { get; set; }
        public int CountedReads { get; private set; }

        [MinValue(nameof(Low)), MaxValue("$" + nameof(Cap))] public int ByFieldAndProperty { get; set; }
        [MaxValue(nameof(DoubleCap))] public int ByMethod { get; set; }
        [MaxValue(nameof(StaticCap))] public int ByStatic { get; set; }
        [MaxValue(nameof(BigCap))] public long Big { get; set; }
        [MaxValue(nameof(CountedCap))] public int Counted { get; set; }
        [MaxValue("Nowhere")] public int Missing { get; set; }
        [MaxValue(nameof(Label))] public int NotANumber { get; set; }
        [MaxValue(nameof(Boom))] public int Throws { get; set; }
        [MinValue(nameof(Cap)), MaxValue(nameof(Low))] public int CrossedOver { get; set; }

        public string Label => "text";
        int DoubleCap() => Cap * 2;
        int Boom() => throw new InvalidOperationException("boom");

        int CountedCap()
        {
            CountedReads++;
            return 100;
        }
    }
}
