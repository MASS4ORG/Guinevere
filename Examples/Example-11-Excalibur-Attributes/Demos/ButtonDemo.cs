using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

// [Button] turns a method into a button: sizes, parameter styles, results, statics and ordering.
/// <summary>Demonstrates methods exposed as form buttons.</summary>
public sealed class ButtonDemo
{
    /// <summary>Number of times an example button was activated.</summary>
    [ReadOnly]
    public int Clicks { get; set; }

    /// <summary>Text the dynamic button reads as its label.</summary>
    public string Verb { get; set; } = "Click";

    /// <summary>Number of clicks on the static button, shared by every instance.</summary>
    [Show, ReadOnly]
    public static int GlobalClicks { get; set; }

    /// <summary>Increments the click count.</summary>
    [Button]
    public void AddClick() => Clicks++;

    /// <summary>A label read from <see cref="Verb"/>.</summary>
    [Button("$Verb")]
    public void Dynamic() => Clicks++;

    /// <summary>A button of a preset size.</summary>
    [Button(ButtonSize.Large)]
    public void Large() => Clicks++;

    /// <summary>A very tall button.</summary>
    [Button("Gigantic", ButtonSize.Gigantic)]
    public void Gigantic() => Clicks++;

    /// <summary>A button 40 pixels tall that sizes to its content and sits at the right.</summary>
    [Button("Right", 40, Stretch = false, ButtonAlignment = 1f)]
    public void Right() => Clicks++;

    /// <summary>A button with an icon at its edge.</summary>
    [Button("Edge icon", Icon = "+", IconAlignment = IconAlignment.LeftEdge)]
    public void WithIcon() => Clicks++;

    /// <summary>Adds an amount; its parameter sits in a compact box and its result shows below.</summary>
    [Button(ButtonStyle.CompactBox)]
    public int Add(int amount) => Clicks += amount;

    /// <summary>Parameters in a framed box with a fold heading, closed at first.</summary>
    [Button(ButtonStyle.Box, Expanded = false)]
    public string Greet(string name, int times = 2) => string.Join(' ', Enumerable.Repeat($"Hello {name}!", times));

    /// <summary>Parameters fold under a toggle beside the button.</summary>
    [Button(ButtonStyle.FoldoutButton, Expanded = false)]
    public void Fold(int value) => Clicks = value;

    /// <summary>Runs with its default argument and shows no editors.</summary>
    [Button(DisplayParameters = false)]
    public void Quiet(int value = 3) => Clicks += value;

    /// <summary>Returns a value that is not shown.</summary>
    [Button(DrawResult = false)]
    public int Hidden() => Clicks;

    /// <summary>A static method; it counts clicks for every instance.</summary>
    [Button]
    public static void Global() => GlobalClicks++;

    /// <summary>Sorts among the fields: this button sits before <see cref="Clicks"/> in the form.</summary>
    [Button, SetOrder(-1)]
    public void First() => Clicks = 0;

    /// <summary>Resets the click count.</summary>
    [Button]
    public void ResetClicks() => Clicks = 0;
}
