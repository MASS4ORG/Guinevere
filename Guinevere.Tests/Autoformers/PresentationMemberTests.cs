using Autoformers;
using JetBrains.Annotations;

namespace Guinevere.Tests.Autoformers;

public class PresentationMemberTests
{
    [Fact]
    public void ReferenceReadsFieldPropertyAndParameterlessMethodOfTheOwner()
    {
        var field = Field(new Source(), nameof(Source.Label), out var failures);

        Assert.True(PresentationMember.TryRead(field, "$Scale", out var scale));
        Assert.Equal(3, scale);
        Assert.True(PresentationMember.TryRead(field, "Label", out var label));
        Assert.Equal("label", label);
        Assert.True(PresentationMember.TryRead(field, "$Half", out var half));
        Assert.Equal(0.5, half);
        Assert.Empty(failures);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankReferenceIsIgnoredWithoutAFailure(string? reference)
    {
        var field = Field(new Source(), nameof(Source.Label), out var failures);

        Assert.False(PresentationMember.TryRead(field, reference, out var value));
        Assert.Null(value);
        Assert.Empty(failures);
    }

    [Theory]
    [InlineData("$Missing", "was not found")]
    [InlineData("Reset", "must be a field")]
    [InlineData("Scaled", "must be a field")]
    [InlineData("Item", "must be a field")]
    public void UnusableMembersReportOnePresentationFailureNamingTheMember(string reference, string reason)
    {
        var field = Field(new Source(), nameof(Source.Label), out var failures);

        Assert.False(PresentationMember.TryRead(field, reference, out var value));
        Assert.Null(value);
        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Presentation, failure.Kind);
        Assert.Contains(reason, failure.Exception.Message);
        Assert.Contains($"'{reference.TrimStart('$')}'", failure.Exception.Message);
    }

    [Fact]
    public void HiddenMemberOfTheSameNameIsAmbiguousAndNotGuessed()
    {
        var field = Field(new Derived(), nameof(Base.Value), out var failures);

        Assert.False(PresentationMember.TryRead(field, nameof(Base.Value), out _));
        var failure = Assert.Single(failures);
        Assert.Contains("is ambiguous", failure.Exception.Message);
    }

    [Fact]
    public void ThrowingPresentationMemberReportsItsOwnExceptionAndReturnsFalse()
    {
        var field = Field(new Source(), nameof(Source.Label), out var failures);

        Assert.False(PresentationMember.TryRead(field, "Explode", out var value));

        Assert.Null(value);
        var failure = Assert.Single(failures);
        Assert.Equal(FormFailureKind.Presentation, failure.Kind);
        Assert.IsType<InvalidOperationException>(failure.Exception);
        Assert.Equal("boom", failure.Exception.Message);
    }

    [Fact]
    public void NumericReferenceParsesInvariantText()
    {
        var field = Field(new Source(), nameof(Source.Label), out var failures);

        Assert.True(PresentationMember.TryNumber(field, "Text", out var number));
        Assert.Equal(12.5, number);
        Assert.Empty(failures);
    }

    [Fact]
    public void NonFiniteNumberIsReportedAndRejected()
    {
        var field = Field(new Source(), nameof(Source.Label), out var failures);

        Assert.False(PresentationMember.TryNumber(field, "Infinite", out _));
        Assert.Contains("finite number", Assert.Single(failures).Exception.Message);
    }

    [Fact]
    public void UnconvertibleNumberReportsAPresentationFailure()
    {
        var field = Field(new Source(), nameof(Source.Label), out var failures);

        Assert.False(PresentationMember.TryNumber(field, "Word", out _));
        Assert.IsType<FormatException>(Assert.Single(failures).Exception);

        failures.Clear();
        Assert.False(PresentationMember.TryNumber(field, "Opaque", out _));
        Assert.IsType<InvalidCastException>(Assert.Single(failures).Exception);
    }

    [Fact]
    public void NullNumberIsUnresolvedWithoutAFailure()
    {
        var field = Field(new Source(), nameof(Source.Label), out var failures);

        Assert.False(PresentationMember.TryNumber(field, "Nothing", out _));
        Assert.Empty(failures);
    }

    [Fact]
    public void FlagAcceptsOnlyBooleanValues()
    {
        var field = Field(new Source(), nameof(Source.Label), out var failures);

        Assert.True(PresentationMember.Flag(field, "Enabled"));
        Assert.Empty(failures);

        Assert.False(PresentationMember.Flag(field, "Scale"));
        Assert.Contains("must return a bool", Assert.Single(failures).Exception.Message);

        failures.Clear();
        Assert.False(PresentationMember.Flag(field, "Missing"));
        Assert.Contains("was not found", Assert.Single(failures).Exception.Message);
    }

    [Fact]
    public void TextResolvesMembersAndKeepsLiteralsAndMissingReferencesVisible()
    {
        var field = Field(new Source(), nameof(Source.Label), out var failures);

        Assert.Equal("plain", PresentationMember.Text(field, "plain"));
        Assert.Equal("label", PresentationMember.Text(field, "$Label"));
        Assert.Equal(string.Empty, PresentationMember.Text(field, "$Nothing"));
        Assert.Empty(failures);

        Assert.Equal("$Missing", PresentationMember.Text(field, "$Missing"));
        Assert.Single(failures);
    }

    static FormField Field(object target, string member, out List<FormFailure> failures)
    {
        var reported = new List<FormFailure>();
        failures = reported;
        var options = new FormOptions { FailureReporter = reported.Add };
        return FormField.ForMember(target.GetType().GetMember(member)[0], target, options);
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    class Base
    {
        public int Value = 1;
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Derived : Base
    {
        public new int Value = 2;
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Source
    {
        public int Scale = 3;
        public bool Enabled = true;
        public string Label { get; set; } = "label";
        public string Text = "12.5";
        public double Infinite = double.PositiveInfinity;
        public string Word = "abc";
        public object Opaque = new();
        public object? Nothing { get; set; }

        public double Half() => 0.5;
        public void Reset() { }
        public int Scaled(int factor) => Scale * factor;
        public int this[int index] => index;
        public int Explode() => throw new InvalidOperationException("boom");
    }
}
