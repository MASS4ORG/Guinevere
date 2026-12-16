namespace MASS4.Attributes;

/// <summary>Adds explicit vertical space before and after a form member or a <c>[Button]</c> method.</summary>
/// <param name="spaceBefore">The pixels to add before the member.</param>
/// <param name="spaceAfter">The pixels to add after the member.</param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method, Inherited = true)]
public sealed class PropertySpaceAttribute(float spaceBefore = 8f, float spaceAfter = 0f) : Attribute
{
    float _spaceBefore = Validate(spaceBefore, nameof(spaceBefore));
    float _spaceAfter = Validate(spaceAfter, nameof(spaceAfter));

    /// <summary>Vertical pixels added before the member.</summary>
    public float SpaceBefore
    {
        get => _spaceBefore;
        set => _spaceBefore = Validate(value, nameof(SpaceBefore));
    }

    /// <summary>Vertical pixels added after the member.</summary>
    public float SpaceAfter
    {
        get => _spaceAfter;
        set => _spaceAfter = Validate(value, nameof(SpaceAfter));
    }

    static float Validate(float value, string parameterName)
    {
        if (!float.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(parameterName, "Property space must be finite.");
        }

        return value;
    }
}
