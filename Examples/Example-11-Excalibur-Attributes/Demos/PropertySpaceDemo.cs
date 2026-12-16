using MASS4.Attributes;

namespace Example11ExcaliburAttributes;

/// <summary>Demonstrates adding space around fields without changing their values or editors.</summary>
public sealed class PropertySpaceDemo
{
    /// <summary>The ordinary field above a spaced field.</summary>
    public string GroupName { get; set; } = "Materials";

    /// <summary>Receives extra room above and below the editor.</summary>
    [PropertySpace(14, 10)]
    public float Opacity { get; set; } = 0.8f;

    /// <summary>Receives only a larger gap before the next control.</summary>
    [PropertySpace(spaceBefore: 24)]
    public bool UseTexture { get; set; } = true;

    /// <summary>Receives space after the property.</summary>
    [PropertySpace(spaceAfter: 16)]
    public string TextureName { get; set; } = "albedo";
}
