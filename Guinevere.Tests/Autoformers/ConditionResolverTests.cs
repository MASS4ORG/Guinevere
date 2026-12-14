using Autoformers;
using JetBrains.Annotations;

namespace Guinevere.Tests.Autoformers;

public class ConditionResolverTests
{
    [Fact]
    public void NonBooleanValueWithoutComparisonIsRejected()
    {
        var bound = ConditionResolver.TryBind(typeof(Model), nameof(Model.Count), false, null, out _, out var failure);

        Assert.False(bound);
        Assert.Contains("must name a bool or reference member", failure!.Message);
    }

    [Fact]
    public void ExpectedValueMustMatchTheMemberType()
    {
        var bound = ConditionResolver.TryBind(typeof(Model), nameof(Model.Mode), true, "Advanced", out _, out var failure);

        Assert.False(bound);
        Assert.Contains("cannot compare", failure!.Message);
    }

    [Fact]
    public void NullExpectedValueComparesAgainstAMissingReference()
    {
        var bound = ConditionResolver.TryBind(typeof(Model), nameof(Model.Reference), true, null, out var read,
            out var failure);

        Assert.True(bound);
        Assert.Null(failure);
        Assert.True(read(new Model()));
        Assert.False(read(new Model { Reference = new object() }));
    }

    [Fact]
    public void NullableValueWithoutComparisonIsTrueWhenPresent()
    {
        Assert.True(ConditionResolver.TryBind(typeof(Model), nameof(Model.Maybe), false, null, out var read, out _));

        Assert.False(read(new Model { Maybe = null }));
        Assert.True(read(new Model { Maybe = 0 }));
    }

    [Theory]
    [InlineData("Nope")]
    [InlineData("Takes")]
    [InlineData("Nothing")]
    public void MemberThatIsNotAFieldPropertyOrValueMethodIsRejected(string member)
    {
        var bound = ConditionResolver.TryBind(typeof(Model), member, false, null, out _, out var failure);

        Assert.False(bound);
        Assert.Contains("must name a field, property, or parameterless value-returning method", failure!.Message);
    }

    [Fact]
    public void MemberHiddenByADerivedTypeIsAmbiguous()
    {
        var bound = ConditionResolver.TryBind(typeof(Derived), nameof(Base.Flag), false, null, out _, out var failure);

        Assert.False(bound);
        Assert.Contains("is ambiguous", failure!.Message);
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    class Base
    {
        public bool Flag { get; set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Derived : Base
    {
        public new bool Flag { get; set; }
    }

    enum Mode { Basic, Advanced }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Model
    {
        public Mode Mode { get; set; }
        public int Count { get; set; } = 1;
        public int? Maybe { get; set; }
        public object? Reference { get; set; }
        public void Nothing() { }
        public int Takes(int value) => value;
    }
}
