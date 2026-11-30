using BlipsAndBlops.Geometry;

namespace InteractiveFiction.Buildings.Models;

/// <summary>One of the city's buildings: a block standing on its footprint, from the ground up.</summary>
/// <param name="Footprint">The ground it stands on.</param>
/// <param name="Height">How tall it is, in map units.</param>
public sealed record Building(OrientedRectangle Footprint, float Height);
