using Autoformers;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class ConditionComparisonTests
{
    [Fact]
    public void ConditionsCompareEnumsAndCheckReferences()
    {
        var target = new Model();
        var fields = FormBuilder.Build(target).Sections.Single().Fields.ToDictionary(static field => field.Name);

        Assert.False(fields[nameof(Model.Advanced)].IsVisible);
        Assert.True(fields[nameof(Model.Basic)].IsVisible);
        Assert.True(fields[nameof(Model.WhenMissing)].IsVisible);
        Assert.True(fields[nameof(Model.AdvancedOnly)].IsReadOnly);
        Assert.False(fields[nameof(Model.DisabledInAdvanced)].IsReadOnly);
        Assert.True(fields[nameof(Model.StaticCondition)].IsVisible);

        target.Mode = Mode.Advanced;
        target.Reference = new object();

        Assert.True(fields[nameof(Model.Advanced)].IsVisible);
        Assert.False(fields[nameof(Model.Basic)].IsVisible);
        Assert.False(fields[nameof(Model.WhenMissing)].IsVisible);
        Assert.False(fields[nameof(Model.AdvancedOnly)].IsReadOnly);
        Assert.True(fields[nameof(Model.DisabledInAdvanced)].IsReadOnly);
    }

    [Fact]
    public void FlagsEnumMatchesWhenEveryBitOfTheValueIsSet()
    {
        var target = new FlagsModel { Permissions = Access.Read };
        var fields = FormBuilder.Build(target).Sections.Single().Fields.ToDictionary(static field => field.Name);

        Assert.True(fields[nameof(FlagsModel.NeedsRead)].IsVisible);
        Assert.False(fields[nameof(FlagsModel.NeedsReadWrite)].IsVisible);
        Assert.False(fields[nameof(FlagsModel.NeedsNothing)].IsVisible);
        Assert.False(fields[nameof(FlagsModel.NeedsPlainMode)].IsVisible);

        target.Permissions = Access.Read | Access.Write | Access.Execute;

        Assert.True(fields[nameof(FlagsModel.NeedsReadWrite)].IsVisible);
        Assert.True(fields[nameof(FlagsModel.NeedsRead)].IsVisible);

        target.Permissions = Access.None;

        Assert.True(fields[nameof(FlagsModel.NeedsNothing)].IsVisible);
        Assert.False(fields[nameof(FlagsModel.NeedsRead)].IsVisible);
    }

    [Fact]
    public void StaticFieldsPropertiesAndMethodsAreConditions()
    {
        StaticModel.Flag = true;
        var fields = FormBuilder.Build(new StaticModel()).Sections.Single().Fields
            .ToDictionary(static field => field.Name);

        Assert.True(fields[nameof(StaticModel.ByField)].IsVisible);
        Assert.True(fields[nameof(StaticModel.ByProperty)].IsVisible);
        Assert.True(fields[nameof(StaticModel.ByMethod)].IsVisible);
        Assert.True(fields[nameof(StaticModel.ByMethod)].IsReadOnly);

        StaticModel.Flag = false;

        Assert.False(fields[nameof(StaticModel.ByField)].IsVisible);
        Assert.False(fields[nameof(StaticModel.ByMethod)].IsReadOnly);
    }

    [Fact]
    public void BoolSecondArgumentSelectsAnimateNotAComparisonValue()
    {
        var animateOnly = new ShowIfAttribute("Flag", false);
        var compared = new ShowIfAttribute("Flag", (object)false);
        var comparedAndAnimated = new HideIfAttribute("Flag", 3, false);

        Assert.False(animateOnly.HasExpectedValue);
        Assert.False(animateOnly.Animate);
        Assert.True(new ShowIfAttribute("Flag").Animate);
        Assert.True(compared.HasExpectedValue);
        Assert.Equal(false, compared.ExpectedValue);
        Assert.True(compared.Animate);
        Assert.Equal(3, comparedAndAnimated.ExpectedValue);
        Assert.False(comparedAndAnimated.Animate);
        Assert.False(new EnableIfAttribute("Flag", animate: false).Animate);
        Assert.False(new DisableIfAttribute("Flag", null, false).Animate);
        Assert.False(new ShowIfAttribute("Flag") { Animate = false }.Animate);
    }

    enum Mode { Basic, Advanced }

    [Flags]
    enum Access { None = 0, Read = 1, Write = 2, Execute = 4 }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class FlagsModel
    {
        public Access Permissions { get; set; }
        public Mode Plain { get; set; }
        [ShowIf(nameof(Permissions), Access.Read)] public int NeedsRead { get; set; }
        [ShowIf(nameof(Permissions), Access.Read | Access.Write)] public int NeedsReadWrite { get; set; }
        [ShowIf(nameof(Permissions), Access.None)] public int NeedsNothing { get; set; }
        [ShowIf(nameof(Plain), Mode.Advanced)] public int NeedsPlainMode { get; set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class StaticModel
    {
        public static bool Flag;
        static bool FlagProperty => Flag;
        static bool FlagMethod() => Flag;
        [ShowIf(nameof(Flag))] public int ByField { get; set; }
        [ShowIf(nameof(FlagProperty))] public int ByProperty { get; set; }
        [ShowIf(nameof(FlagMethod)), DisableIf(nameof(FlagMethod))] public int ByMethod { get; set; }
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class Model
    {
        public Mode Mode { get; set; }
        public object? Reference { get; set; }
        [ShowIf(nameof(Mode), Mode.Advanced)] public int Advanced { get; set; }
        [HideIf(nameof(Mode), Mode.Advanced)] public int Basic { get; set; }
        [HideIf(nameof(Reference))] public int WhenMissing { get; set; }
        [EnableIf(nameof(Mode), Mode.Advanced)] public int AdvancedOnly { get; set; }
        [DisableIf(nameof(Mode), Mode.Advanced)] public int DisabledInAdvanced { get; set; }
        [ShowIf(nameof(Always))] public int StaticCondition { get; set; }
        static bool Always() => true;
    }
}
