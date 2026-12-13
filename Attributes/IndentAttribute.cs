namespace MASS4.Attributes;

/// <summary>Adds horizontal indentation to a field row.</summary>
public sealed class IndentAttribute : Attribute
{
    /// <summary>Creates an indentation annotation.</summary>
    public IndentAttribute(float amount = 12f)
    {
        if (!float.IsFinite(amount) || amount < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(amount));
        }

        Amount = amount;
    }

    /// <summary>The indentation in pixels.</summary>
    public float Amount { get; }
}
