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

    enum Mode { Basic, Advanced }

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
