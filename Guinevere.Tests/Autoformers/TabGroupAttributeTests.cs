using Autoformers;
using JetBrains.Annotations;
using MASS4.Attributes;

namespace Guinevere.Tests.Autoformers;

public class TabGroupAttributeTests
{
    [Fact]
    public void DefaultAndNamedTabSetsHaveIndependentNames()
    {
        var groups = FormBuilder.Build(new TabSettings()).Sections[0].Layout
            .Select(static item => item.Group!.Name).ToArray();

        Assert.Equal(["Default/General", "Default/Audio", "Other/General", "Other/Audio"], groups);
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    sealed class TabSettings
    {
        [TabGroup("General")] public int General { get; set; }
        [TabGroup("Audio")] public int Audio { get; set; }
        [TabGroup("Other", "General")] public int OtherGeneral { get; set; }
        [TabGroup("Other/Audio")] public int OtherAudio { get; set; }
    }
}
