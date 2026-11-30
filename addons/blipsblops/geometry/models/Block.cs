namespace BlipsAndBlops.Geometry;

/// <summary>A box standing upright on a footprint, from one height to another: such as a building.</summary>
/// <param name="Footprint">The ground it stands on, as (X, Z) of the world.</param>
/// <param name="Bottom">The height of its base.</param>
/// <param name="Top">The height of its top.</param>
public sealed record Block(OrientedRectangle Footprint, float Bottom, float Top)
{
    /// <summary>How tall it is.</summary>
    public float Height => Top - Bottom;
}
