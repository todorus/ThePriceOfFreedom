using System.Numerics;
using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Locations.Models;

namespace InteractiveFiction.Roads.Models;

/// <summary>A point of the road network the player can drive through, such as a junction or a bend.</summary>
/// <param name="Id">Identifies the node within the network.</param>
/// <param name="Position">Where the node lies, relative to the map; the map's ground is the plane <c>Y = 0</c>.</param>
public sealed record RoadNode(RoadNodeId Id, Vector3 Position) : IIdentifiable<RoadNodeId>
{
    /// <summary>The location that lies at this node, or <c>null</c> for a plain road node.</summary>
    public LocationId? Location { get; init; }
}
