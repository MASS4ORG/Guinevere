using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Demonstrates tab groups, button groups and toggle groups.</summary>
public sealed class TabsDemo
{
    /// <summary>A member on the first page of a tab group with an icon and a colored name.</summary>
    [TabGroup("Player", "General", "★", TextColor = "orange", UseFixedHeight = true)]
    public string PlayerName { get; set; } = "Guinevere";

    /// <summary>A second member on the same tab.</summary>
    [TabGroup("Player", "General")]
    public int Level { get; set; } = 3;

    /// <summary>A member on the second tab, which is taller than the first.</summary>
    [TabGroup("Player", "Stats", TextColor = "blue")]
    public int Strength { get; set; } = 10;

    /// <summary>Another stat on the same tab.</summary>
    [TabGroup("Player", "Stats")]
    public int Agility { get; set; } = 8;

    /// <summary>A member on two tabs of another group: stacked attributes show it on each.</summary>
    [TabGroup("Shared", "One")]
    [TabGroup("Shared", "Two")]
    public bool OnBothTabs { get; set; }

    /// <summary>A tab group nested in a horizontal group by a path in the group argument.</summary>
    [HorizontalGroup("Split")]
    [TabGroup("Split/Parameters", "A")]
    public string ParameterA { get; set; } = "a";

    /// <summary>The second tab of the nested group.</summary>
    [TabGroup("Split/Parameters", "B")]
    public int ParameterB { get; set; }

    /// <summary>A button row whose buttons do not stretch and sit at the right.</summary>
    [ButtonGroup("Actions", ButtonHeight = 28, Stretch = false, ButtonAlignment = 1f)]
    [Button(Icon = "✓")]
    public void Apply() { }

    /// <summary>The second button of the row.</summary>
    [ButtonGroup("Actions")]
    public void Reset() { }

    /// <summary>The controller of the first toggle group.</summary>
    public bool UseFog { get; set; } = true;

    /// <summary>A member of the first toggle group; expanding it collapses the other toggle group.</summary>
    [ToggleGroup(nameof(UseFog), groupTitle: "Fog")]
    public float FogDensity { get; set; } = 0.3f;

    /// <summary>The controller of the second toggle group.</summary>
    public bool UseRain { get; set; }

    /// <summary>A member of the second toggle group.</summary>
    [ToggleGroup(nameof(UseRain), groupTitle: "Rain")]
    public float RainAmount { get; set; } = 0.5f;
}
