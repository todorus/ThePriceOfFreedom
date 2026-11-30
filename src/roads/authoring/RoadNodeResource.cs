#nullable enable

using System;
using Godot;
using InteractiveFiction.Locations.Authoring;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Roads.Models;

namespace InteractiveFiction.Roads.Authoring;

/// <summary>
/// A point of the city's road network, authored inside a <see cref="RoadNetworkResource"/>. The city map editor
/// places these; the Inspector can fine-tune them.
/// </summary>
[Tool]
[GlobalClass]
public partial class RoadNodeResource : Resource
{
    private string _id;
    private Vector3 _position;
    private LocationResource? _location;

    public RoadNodeResource()
    {
        _id = Guid.NewGuid().ToString();
    }

    /// <summary>Identifies the node within its network. Nothing shows it to the player.</summary>
    [ExportCategory("Identity")]
    [Export]
    public string Id
    {
        get => _id;
        set
        {
            if (_id == value)
                return;
            _id = value;
            EmitChanged();
        }
    }

    /// <summary>Where the node lies, relative to the map node; the map's ground is <c>Y = 0</c>.</summary>
    [ExportCategory("Placement")]
    [Export]
    public Vector3 Position
    {
        get => _position;
        set
        {
            if (_position == value)
                return;
            _position = value;
            EmitChanged();
        }
    }

    /// <summary>The location that lies at this node, or none for a plain road node.</summary>
    [ExportCategory("Location")]
    [Export]
    public LocationResource? Location
    {
        get => _location;
        set
        {
            if (ReferenceEquals(_location, value))
                return;
            _location = value;
            EmitChanged();
        }
    }

    public RoadNode ToRoadNode() =>
        new(new RoadNodeId(Id ?? ""), new System.Numerics.Vector3(Position.X, Position.Y, Position.Z))
        {
            Location = Location is null ? null : new LocationId(Location.Id ?? ""),
        };
}
