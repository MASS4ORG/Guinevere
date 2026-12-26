using System.Numerics;
using MASS4.Timeline;

namespace Example05;

/// <summary>Samples the example scene from its authored baseline for every seek.</summary>
public sealed class ScenePreview
{
    /// <summary>Gets or sets the bound object position.</summary>
    public Vector2 Position { get; set; }
    /// <summary>Gets or sets the bound uniform scale.</summary>
    public float Scale { get; set; } = 1;
    /// <summary>Gets or sets the bound rotation in radians.</summary>
    public float Rotation { get; set; }
    /// <summary>Gets or sets the bound activation state.</summary>
    public bool Active { get; set; } = true;

    /// <summary>Restores defaults and applies active channels independently of the previous seek state.</summary>
    public void Evaluate(TimelineProgram program, TimelineDocument document, TimelineTime time)
    {
        Position = Vector2.Zero;
        Scale = 1;
        Rotation = 0;
        Active = true;
        program.Evaluate(document, time);
    }
}
