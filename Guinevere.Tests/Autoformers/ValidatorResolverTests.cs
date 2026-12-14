using Autoformers;
using JetBrains.Annotations;

namespace Guinevere.Tests.Autoformers;

public class ValidatorResolverTests
{
    [Theory]
    [InlineData("Label")]
    [InlineData("Text")]
    public void NonBooleanMemberIsRejectedWithItsFailure(string member)
    {
        var bound = ValidatorResolver.TryBind(typeof(Model), member, typeof(string), out _, out var failure);

        Assert.False(bound);
        Assert.Contains("must name a bool field", failure!.Message);
    }

    [Fact]
    public void MethodParameterMustAcceptTheFieldValueType()
    {
        Assert.False(ValidatorResolver.TryBind(typeof(Model), nameof(Model.Check), typeof(string), out _, out var failure));
        Assert.Contains("must name a bool field", failure!.Message);

        Assert.True(ValidatorResolver.TryBind(typeof(Model), nameof(Model.Check), typeof(int), out var isValid, out var none));
        Assert.Null(none);
        Assert.True(isValid(new Model(), 4));
        Assert.False(isValid(new Model(), 0));
    }

    [Fact]
    public void OverloadsThatBothFitTheValueTypeAreAmbiguous()
    {
        var bound = ValidatorResolver.TryBind(typeof(Model), nameof(Model.Overloaded), typeof(int), out _, out var failure);

        Assert.False(bound);
        Assert.Contains("is ambiguous for this value type", failure!.Message);
    }

    [Fact]
    public void ParameterlessBooleanMethodValidatesWithoutTheValue()
    {
        Assert.True(ValidatorResolver.TryBind(typeof(Model), nameof(Model.IsReady), typeof(string), out var isValid, out _));

        Assert.True(isValid(new Model(), "anything"));
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Model
    {
        public string Label = "";
        public string Text { get; } = "";
        public bool IsReady() => true;
        public bool Check(int value) => value > 0;
        public bool Overloaded() => true;
        public bool Overloaded(int value) => value > 0;
    }
}
