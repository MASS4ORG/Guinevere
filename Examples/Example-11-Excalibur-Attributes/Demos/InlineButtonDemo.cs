using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

// [InlineButton] adds buttons beside a field; its method takes nothing or the value, and may return a new one.
/// <summary>Demonstrates buttons drawn beside a field.</summary>
public sealed class InlineButtonDemo
{
    /// <summary>Shows or hides the reset button.</summary>
    public bool AllowReset { get; set; } = true;

    /// <summary>A count with a colored reset button that can be hidden and a button that doubles it.</summary>
    [InlineButton(nameof(Reset), "Reset", ShowIf = nameof(AllowReset), ButtonColor = "#a33", TextColor = "White")]
    [InlineButton(nameof(Double), Icon = "x2", IconAlignment = IconAlignment.RightOfText)]
    public int Count { get; set; } = 4;

    /// <summary>A name with a button that fills it in from the method's return value.</summary>
    [InlineButton(nameof(Random))]
    public string Name { get; set; } = "";

    /// <summary>A button whose method receives the current value.</summary>
    [InlineButton(nameof(Shout))]
    public string Message { get; set; } = "hello";

    /// <summary>The last message passed to the shout button.</summary>
    [ReadOnly]
    public string Shouted { get; set; } = "";

    void Reset() => Count = 0;

    int Double(int value) => value * 2;

    string Random() => $"Name {Environment.TickCount % 100}";

    void Shout(string value) => Shouted = value.ToUpperInvariant();
}
