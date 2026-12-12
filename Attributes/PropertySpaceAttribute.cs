namespace MASS4.Attributes;

/// <summary>Adds explicit vertical space before and after a form member.</summary>
/// <param name="spaceBefore">The pixels to add before the member.</param>
/// <param name="spaceAfter">The pixels to add after the member.</param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = true)]
public sealed class PropertySpaceAttribute(float spaceBefore = 0f, float spaceAfter = 0f) : Attribute
{
    /// <summary>Vertical pixels added before the member.</summary>
    public float SpaceBefore { get; } = Validate(spaceBefore, nameof(spaceBefore));

    /// <summary>Vertical pixels added after the member.</summary>
    public float SpaceAfter { get; } = Validate(spaceAfter, nameof(spaceAfter));

    static float Validate(float value, string parameterName)
    {
        if (!float.IsFinite(value) || value < 0f)
        {
            throw new ArgumentOutOfRangeException(parameterName, "Property space must be finite and nonnegative.");
        }

        return value;
    }
}
