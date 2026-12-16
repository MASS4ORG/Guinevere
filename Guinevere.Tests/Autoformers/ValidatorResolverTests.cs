using Autoformers;
using JetBrains.Annotations;
using MASS4.Attributes;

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
        Assert.True(isValid(new Model(), 4, "").IsValid);
        Assert.False(isValid(new Model(), 0, "").IsValid);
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

        Assert.True(isValid(new Model(), "anything", "").IsValid);
    }

    [Fact]
    public void UnresolvedValidatorFailsEverySubmission()
    {
        Assert.False(ValidatorResolver.TryBind(typeof(Model), "Missing", typeof(int), out var check, out var failure));

        Assert.NotNull(failure);
        Assert.False(check(new Model(), 4, "").IsValid);
    }

    [Fact]
    public void ValidatorMethodMayReplaceMessageAndSeverity()
    {
        Assert.True(ValidatorResolver.TryBind(typeof(Model), nameof(Model.Warn), typeof(int), out var check, out _));

        var outcome = check(new Model(), 0, "default");

        Assert.False(outcome.IsValid);
        Assert.Equal("too small", outcome.Message);
        Assert.Equal(ValidationSeverity.Warning, outcome.Severity);
    }

    [Fact]
    public void ValidatorMethodWithOnlyMessageLeavesSeverityToTheAttribute()
    {
        Assert.True(ValidatorResolver.TryBind(typeof(Model), nameof(Model.Note), typeof(int), out var check, out _));

        var outcome = check(new Model(), 0, "default");

        Assert.False(outcome.IsValid);
        Assert.Equal("noted", outcome.Message);
        Assert.Null(outcome.Severity);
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

        public bool Warn(int value, ref string? message, ref InfoBoxType? messageType)
        {
            if (value > 0)
            {
                return true;
            }

            message = "too small";
            messageType = InfoBoxType.Warning;
            return false;
        }

        public bool Note(int value, ref string? message)
        {
            message = "noted";
            return value > 0;
        }
    }
}
