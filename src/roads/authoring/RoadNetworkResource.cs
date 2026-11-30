#nullable enable

using System.Collections.Immutable;
using System.Linq;
using Godot;
using Godot.Collections;
using InteractiveFiction.Roads.Models;

namespace InteractiveFiction.Roads.Authoring;

/// <summary>
/// The city's road network, authored as a <c>.tres</c>: the nodes the player drives through, the roads between
/// them, and the locations that lie at nodes. Edit it with the city map editor by selecting a
/// <c>RoadNetworkNode</c> that shows it in a 3D scene.
/// </summary>
[Tool]
[GlobalClass]
public partial class RoadNetworkResource : Resource
{
    private Array<RoadNodeResource> _nodes = new();
    private Array<RoadResource> _roads = new();
    private Vector2[] _limits = [];

    [ExportCategory("Network")]
    [Export]
    public Array<RoadNodeResource> Nodes
    {
        get => _nodes;
        set
        {
            _nodes = value ?? new();
            EmitChanged();
        }
    }

    [Export]
    public Array<RoadResource> Roads
    {
        get => _roads;
        set
        {
            _roads = value ?? new();
            EmitChanged();
        }
    }

    /// <summary>
    /// The city's outline on the ground plane, as (X, Z) points relative to the map node; the last point joins the
    /// first. The city's buildings stand inside it. Draw it with the city map editor's Limit tool.
    /// </summary>
    [ExportCategory("City limits")]
    [Export]
    public Vector2[] Limits
    {
        get => _limits;
        set
        {
            _limits = value ?? [];
            EmitChanged();
        }
    }

    /// <summary>Builds the runtime city limits.</summary>
    public CityLimits ToCityLimits() =>
        new(Limits.Select(point => new System.Numerics.Vector2(point.X, point.Y)).ToImmutableList());

    /// <summary>
    /// Builds the runtime network. Empty entries, a node whose id is already taken and roads with an unassigned or
    /// unknown end are skipped; when two nodes hold the same location, the later one keeps it.
    /// </summary>
    public RoadNetwork ToRoadNetwork()
    {
        var network = Nodes
            .Where(node => node is not null)
            .Select(node => node.ToRoadNode())
            .Aggregate(RoadNetwork.Empty, (current, node) => current.Contains(node.Id) ? current : current.AddNode(node));
        return Roads
            .Where(road => road is not null)
            .Select(road => road.ToRoad())
            .OfType<Road>()
            .Where(road => network.Contains(road.A) && network.Contains(road.B))
            .Aggregate(network, (current, road) => current.Connect(road.A, road.B));
    }
}
