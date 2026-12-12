using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Demonstrates neutral information, cautions and errors that leave their fields editable.</summary>
public sealed class InfoBoxDemo
{
    /// <summary>A note above the description.</summary>
    [InfoBox("This value is stored locally.")]
    public string Description { get; set; } = "A useful note";

    /// <summary>A warning above a configurable timeout.</summary>
    [InfoBox("Short timeouts can interrupt long operations.", InfoBoxType.Warning)]
    public float TimeoutSeconds { get; set; } = 5f;

    /// <summary>An error callout that still leaves the retry count editable.</summary>
    [InfoBox("The last operation failed. Adjust the retry count and try again.", InfoBoxType.Error)]
    public int RetryCount { get; set; } = 3;
}
